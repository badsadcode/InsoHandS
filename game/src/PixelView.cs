using Godot;
namespace InsoHandS;

/// <summary>
/// The whole trick: a real 3D scene with real lights, drawn very small and shown very large.
/// Seen from above, the camera only stands on whole pixels, and what is left over moves the finished picture, so nothing crawls or shimmers.
/// In first person (`First`) it stands in the head of the hero, and Hands draws what they hold.
/// </summary>
public partial class PixelView : Control
{
	/// <summary>pixels per metre across the screen; the same number as `grid` in the floor shader</summary>
	public const float PerMetre = 32;
	private const int Rows = 360, Margin = 2; private const float Pitch = 54;
	public readonly SubViewport World = new() { Name = "World", OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Disabled, PositionalShadowAtlasSize = 4096, HandleInputLocally = false };
	public readonly Camera3D Camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, RotationDegrees = new(-Pitch, 0, 0), Near = 1, Far = 70 };
	/// <summary>real pixels for one of ours</summary>
	public int Zoom { get; private set; } = 3;
	public Vector2I Size2 { get; private set; }
	public float Hurt, Dread; public bool Retro = true;
	private readonly TextureRect _picture = new() { TextureFilter = TextureFilterEnum.Nearest, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
	private readonly ShaderMaterial _look = new() { Shader = GD.Load<Shader>("res://shaders/screen.gdshader") };
	private bool _first = true; private float _bob, _low, _eyeZ = -99, _lean; private WorldEnvironment _air = null!; public readonly Hands Hands = new();
	/// <summary>where the player looks, as in Actor.Yaw, and how far up; `Speed` of the mouse is 1 to 20</summary>
	public float Yaw, Tilt; public int Speed = 8;
	public Vector3 Muzzle => Hands.Muzzle;
	public bool First { get => _first; set { _first = value; if (IsInsideTree()) Lens(); } }
	/// <summary>from above with perspective: what is near is bigger, and walls lean outwards</summary>
	public bool Deep { get => _deep; set { _deep = value; if (IsInsideTree()) Lens(); } }
	private bool _deep; private const float DeepFov = 40; private float Away => _deep ? Size2.Y / PerMetre / 2 / Mathf.Tan(Mathf.DegToRad(DeepFov / 2)) : 34;
	private void Lens()
	{
		Hands.Visible = _first; if (_first) { Camera.Projection = Camera3D.ProjectionType.Perspective; Camera.Fov = 66; Camera.Near = 0.03f; Camera.Far = 90; } else { Camera.Projection = _deep ? Camera3D.ProjectionType.Perspective : Camera3D.ProjectionType.Orthogonal; Camera.Fov = DeepFov; Camera.RotationDegrees = new(-Pitch, 0, 0); Camera.Near = 1; Camera.Far = 70; }
		var e = _air.Environment; e.VolumetricFogLength = _first ? 36 : 60; e.VolumetricFogDensity = _first ? 0.03f : 0.022f; e.AmbientLightEnergy = _first ? 0.045f : 0.025f; Fit();
	}
	public void Turn(Vector2 by) { var k = 0.00028f * Speed; Yaw -= by.X * k; Tilt = Mathf.Clamp(Tilt - by.Y * k, -1.35f, 1.35f); }
	/// <summary>`slope`: where the bot looks; a player moves Yaw and Tilt with the mouse</summary>
	public void Stand(Hero h, float dt, float? slope)
	{
		if (slope is { } s) { var k = 1 - Mathf.Exp(-14 * dt); Yaw = Mathf.LerpAngle(Yaw, Actor.Yaw(h.Aim), k); Tilt = Mathf.Lerp(Tilt, Mathf.Atan(s), k); }
		_shake = Mathf.Max(0, _shake - dt * 2.6f); Hurt = Mathf.Max(0, Hurt - dt * 1.6f); Tell(); var speed = h.Dead ? 0 : h.Velocity.Length(); _bob += dt * speed * 2.75f; _low = Mathf.MoveToward(_low, h.Dead ? 1.3f : h.Rolling ? 0.8f : 0, dt * (h.Dead ? 2.4f : 5)); _lean = Mathf.MoveToward(_lean, h.Dead ? 1.1f : 0, dt * 1.6f);
		_eyeZ = Mathf.Abs(_eyeZ - h.Z) > 1.5f ? h.Z : Mathf.Lerp(_eyeZ, h.Z, 1 - Mathf.Exp(-18 * dt)); var swing = Mathf.Min(1, speed / 3); var j = _shake * _shake * 0.05f; var side = new Vector3(-Mathf.Cos(Yaw), 0, Mathf.Sin(Yaw)); // to the right
		Camera.Position = new Vector3(h.At.X, _eyeZ + 1.62f - _low + Mathf.Sin(_bob * 2) * 0.028f * swing, h.At.Y) + side * Mathf.Cos(_bob) * 0.02f * swing; Camera.Rotation = new(Tilt + _dice.RandfRange(-j, j), Yaw + Mathf.Pi + _dice.RandfRange(-j, j), _lean + _dice.RandfRange(-j, j) * 0.6f - (h.Rolling ? Mathf.Sin(h.Roll * 7.5f) * 0.12f : 0)); _picture.Position = -Vector2.One * Margin * Zoom; _rest = Vector2.Zero;
		Hands.Tick(h, _bob, swing, dt);
	}
	private void Tell() { _look.SetShaderParameter("hurt", Hurt); _look.SetShaderParameter("dread", Dread); _look.SetShaderParameter("retro", Retro ? 1f : 0f); }
	public bool Behind(Vector3 p) => (_first || _deep) && Camera.IsPositionBehind(p);
	private Vector2 _rest; private Vector3 _focus; private float _shake; private readonly RandomNumberGenerator _dice = new();

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; AddChild(World); World.AddChild(Camera); Camera.MakeCurrent();
		var lines = new MeshInstance3D { Mesh = new QuadMesh { Size = new(2, 2) }, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader"), RenderPriority = -100 }, CustomAabb = new Aabb(Vector3.One * -500, Vector3.One * 1000), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new(0, 0, -5) };
		Camera.AddChild(lines); _picture.Texture = World.GetTexture(); _picture.Material = _look; _picture.MouseFilter = MouseFilterEnum.Ignore; AddChild(_picture);
		World.AddChild(_air = new WorldEnvironment { Environment = Air() }); Camera.AddChild(Hands); GetViewport().SizeChanged += Fit; Lens();
	}

	private static Godot.Environment Air() => new()
	{
		BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new(0.3f, 0.56f, 0.66f), AmbientLightEnergy = 0.025f, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
		TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.25f, SsaoEnabled = true, SsaoRadius = 0.8f, SsaoIntensity = 2.6f, SsilEnabled = true, SsilRadius = 4, SsilIntensity = 1.1f, SsrEnabled = true, SsrMaxSteps = 48, SsrDepthTolerance = 0.4f,
		GlowEnabled = true, GlowIntensity = 0.75f, GlowBloom = 0.04f, GlowHdrThreshold = 1.0f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
		VolumetricFogEnabled = true, VolumetricFogDensity = 0.022f, VolumetricFogAlbedo = new(0.62f, 0.9f, 0.86f), VolumetricFogLength = 60, VolumetricFogDetailSpread = 1, VolumetricFogAmbientInject = 0, VolumetricFogTemporalReprojectionEnabled = true,
	};

	private void Fit()
	{
		var window = GetViewportRect().Size; if (window.Y < 10) return; Zoom = Math.Max(1, Mathf.RoundToInt(window.Y / Rows));
		Size2 = new(Mathf.CeilToInt(window.X / Zoom) + Margin * 2, Mathf.CeilToInt(window.Y / Zoom) + Margin * 2); World.Size = Size2; if (!_first && !_deep) Camera.Size = Size2.Y / PerMetre; _picture.Size = (Vector2)Size2 * Zoom;
	}

	public void Shake(float much) => _shake = Mathf.Min(1, _shake + much);
	public void Jump(Vector3 focus) => _focus = focus;

	public void Follow(Vector3 focus, float dt)
	{
		_focus = _focus.Lerp(focus, 1 - Mathf.Exp(-7 * dt)); _shake = Mathf.Max(0, _shake - dt * 2.6f); Hurt = Mathf.Max(0, Hurt - dt * 1.6f);
		Tell();
		var b = Camera.Basis; var s = _shake * _shake * 0.45f; var eye = _focus + b.Z * Away + b.X * _dice.RandfRange(-s, s) + b.Y * _dice.RandfRange(-s, s);
		if (_deep) { Camera.Position = eye; _rest = Vector2.Zero; _picture.Position = -Vector2.One * Margin * Zoom; return; } // no grid to stand on when sizes change with distance
		float x = eye.Dot(b.X) * PerMetre, y = eye.Dot(b.Y) * PerMetre, sx = Mathf.Round(x), sy = Mathf.Round(y);
		Camera.Position = b.X * (sx / PerMetre) + b.Y * (sy / PerMetre) + b.Z * eye.Dot(b.Z); _rest = new(x - sx, y - sy);
		_picture.Position = (new Vector2(-_rest.X, _rest.Y) - Vector2.One * Margin) * Zoom;
	}

	/// <summary>where a point of the world is on the small picture, counted from the corner of the window</summary>
	public Vector2 ToScreen(Vector3 p) => Camera.UnprojectPosition(p) + _picture.Position / Zoom;
	/// <summary>the point at height y under the mouse</summary>
	public Vector2 ToWorld(Vector2 window, float y)
	{
		var at = (window - _picture.Position) / Zoom; Vector3 o = Camera.ProjectRayOrigin(at), d = Camera.ProjectRayNormal(at); var p = o + d * ((y - o.Y) / d.Y); return new(p.X, p.Z);
	}
}
