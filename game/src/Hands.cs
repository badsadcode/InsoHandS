using Godot;
namespace InsoHandS;

/// <summary>
/// What the hero sees of himself in first person: gloves, sleeves and a weapon. Everything is built close to the eye and small, which looks the same
/// as far and big but never pokes through a wall. It is on a layer of its own that the torch doesn't light, or it would glare.
/// </summary>
public partial class Hands : Node3D
{
	private const float Small = 0.3f; private readonly Dictionary<string, Node3D> _held = []; private readonly Node3D _right = new(), _left = new(); private Node3D _arm = null!; private OmniLight3D _light = null!; private float _kick, _raise, _bright; private string _now = ""; private float _age; private Vector3 _sway; private Vector2 _look;
	/// <summary>where the shot leaves, in the world</summary>
	public Vector3 Muzzle => GlobalTransform * new Vector3(0.14f, -0.13f, -0.75f);

	public override void _Ready()
	{
		Scale = Vector3.One * Small; AddChild(_right); AddChild(_left); foreach (var n in (string[])["pistol", "shotgun", "arc", "wrench", "axe"]) { var m = Game.Model(n, 1, Vector3.Zero, new(0, Mathf.Pi, 0)); _right.AddChild(m); _held[n] = m; m.Visible = false; }
		_right.AddChild(_arm = Arm(1)); _left.AddChild(Arm(-1)); AddChild(_light = new OmniLight3D { Position = new(-0.5f, 0.7f, 0.3f), OmniRange = 1.2f, LightCullMask = 2, LightVolumetricFogEnergy = 0, LightSpecular = 0.4f, LightColor = new(1f, 0.93f, 0.82f) });
		foreach (var g in FindChildren("*", "GeometryInstance3D", true, false).Cast<GeometryInstance3D>()) { g.Layers = 2; g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
	}
	/// <summary>a rubber glove round the grip, and a sleeve that leaves the picture</summary>
	private static MeshInstance3D Arm(int side)
	{
		var k = new MeshKit(); Color glove = new(0.05f, 0.15f, 0.16f, 0.5f), coat = new(0.3f, 0.32f, 0.32f);
		k.At = new Transform3D(new Basis(Vector3.Right, 0.35f), new(0, -0.05f, 0.02f)); k.Paint(glove, 0.35f).Box(new(0, -0.045f, 0), new(0.085f, 0.1f, 0.1f), 0.02f); for (var i = 0; i < 4; i++) k.Box(new(-side * 0.034f, -0.04f + i * 0.024f, -0.045f), new(0.075f, 0.021f, 0.05f), 0.006f); k.Box(new(side * 0.03f, 0.03f, -0.03f), new(0.03f, 0.035f, 0.085f), 0.008f);
		k.At = new Transform3D(new Basis(Vector3.Up, side * 0.32f) * new Basis(Vector3.Right, Mathf.Pi / 2 + 0.42f), new(side * 0.01f, -0.07f, 0.06f)); k.Paint(glove, 0.35f).Box(Vector3.Zero, new(0.07f, 0.13f, 0.066f), 0.012f); k.Paint(coat, 0.85f).Box(new(0, 0.11f, 0), new(0.095f, 0.6f, 0.09f), 0.012f); k.At = Transform3D.Identity;
		return new MeshInstance3D { Mesh = k.Mesh(LabKit.Material), Scale = Vector3.One * 0.82f };
	}

	public void Tick(Hero h, float bob, float swing, float dt)
	{
		var want = h.Armed ? h.Gun.Model : h.HasAxe ? "axe" : "wrench"; if (want != _now) { _now = want; _raise = h.SwingPart >= 0 ? 0 : 1; foreach (var (n, m) in _held) m.Visible = n == want; }
		_age += dt; _raise = Mathf.MoveToward(_raise, h.Dead ? 1.6f : 0, dt * 4); if (h.SinceShot < dt * 1.5f) _kick = h.Weapon == 1 ? 1 : h.Weapon == 2 ? 0.5f : 0.55f; _kick = Mathf.Max(0, _kick - dt * 5);
		var view = new Vector2(GetParent<Node3D>().Rotation.Y, GetParent<Node3D>().Rotation.X); var d = new Vector2(Mathf.AngleDifference(_look.X, view.X), view.Y - _look.Y); _look = view; _sway = _sway.Lerp(new Vector3(d.X, d.Y, 0).LimitLength(0.12f) * 0.6f, 1 - Mathf.Exp(-10 * dt)); // the hands come a little later than the eyes
		Vector3 at, turn; var two = h.Gun.Long; var part = h.SwingPart; var move = new Vector3(Mathf.Cos(bob) * 0.018f, -Mathf.Abs(Mathf.Sin(bob)) * 0.02f, 0) * swing + new Vector3(0, Mathf.Sin(_age * 1.5f) * 0.003f, 0);
		if (h.Armed)
		{
			at = two ? new(0.17f, -0.2f, -0.36f) : new(0.16f, -0.19f, -0.46f); turn = new(0.02f, 0.05f, 0); at += new Vector3(0, _kick * 0.03f, _kick * 0.1f); turn.X += _kick * _kick * 0.3f;
			if (h.ReloadPart is >= 0 and var r) { var dip = Mathf.Sin(Mathf.Min(1, r * 1.04f) * Mathf.Pi); at += new Vector3(-0.05f, -0.09f * dip, 0.04f * dip); turn += new Vector3(0.45f * dip, 0.35f * dip, -0.5f * dip); }
			_left.Visible = true; _left.Position = two ? at + new Vector3(-0.02f, -0.005f, -0.27f) - new Vector3(0, 0, _kick * 0.05f) : at + new Vector3(-0.05f, -0.03f, 0.01f); if (h.ReloadPart is >= 0 and var q) _left.Position += new Vector3(-0.03f, -0.16f * Mathf.Abs(Mathf.Sin(q * Mathf.Tau)), 0.1f); _left.Rotation = new(0.1f, -0.35f, 0.25f);
		}
		else
		{
			_left.Visible = false; part = part < 0 ? 1 : part; var hit = h.SwingKind; // up, through the middle of the picture, and out
			float u = Mathf.SmoothStep(0.12f, 0.5f, part), back = Mathf.SmoothStep(0.62f, 1, part); var side = hit == 1 ? -1 : 1;
			var from = hit == 2 ? new Vector3(0.06f, 0.12f, -0.34f) : new(0.27f * side, 0.02f, -0.4f); var to = hit == 2 ? new Vector3(0.02f, -0.26f, -0.55f) : new(-0.2f * side, -0.17f, -0.5f); Vector3 tf = hit == 2 ? new(0.7f, 0, 0) : new(0.1f, 0, -0.7f * side), tt = hit == 2 ? new(-1.7f, 0, 0) : new(-1.1f, 0, 1.35f * side); Vector3 rest = new(0.22f, -0.24f, -0.45f), tr = new(-0.35f, 0, -0.25f);
			at = from.Lerp(to, u).Lerp(rest, back); turn = tf.Lerp(tt, u).Lerp(tr, back);
		}
		_right.Position = at + move + new Vector3(_sway.X, -_sway.Y, 0) + Vector3.Down * _raise * 0.4f; _right.Rotation = turn + new Vector3(-_raise * 0.7f, _sway.X, 0); 
		// the weapon turns in the fist; the elbow stays down
		_arm.Quaternion = h.Armed ? Quaternion.Identity : _right.Quaternion.Inverse() * Quaternion.FromEuler(turn * new Vector3(0.25f, 1, 0.3f)); if (_left.Visible) _left.Position += move + new Vector3(_sway.X, -_sway.Y, 0) + Vector3.Down * _raise * 0.4f;
		_bright = Mathf.MoveToward(_bright, (h.Torch ? 0.17f : 0.05f) + _kick * 1.2f, dt * 12); _light.LightEnergy = _bright;
	}
}
