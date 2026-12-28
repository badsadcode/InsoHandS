using Godot;
namespace InsoHandS;

/// <summary>Every small thing that flies: sparks, goo, splinters, dust. One mesh, many copies, moved by hand. Splinters stay where they land.</summary>
public partial class Bits : MultiMeshInstance3D
{
	private const int Max = 1600;
	private struct Bit { public Vector3 At, V; public Color C; public float Size, Glow, Fall, Life, Full, Turn; public bool Stay; public int Wet; }
	private readonly Bit[] _b = new Bit[Max]; private int _next; private readonly float[] _buffer = new float[Max * 20]; private readonly Random _r = new();
	public Game Game = null!;
	public override void _Ready()
	{
		Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new BoxMesh { Size = Vector3.One, Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bit.gdshader") } }, InstanceCount = Max };
		CustomAabb = new Aabb(new(-10, -8, -10), new(200, 40, 200)); CastShadow = ShadowCastingSetting.Off;
	}
	private float R(float a, float b) => a + (b - a) * _r.NextSingle();
	private void Add(Bit b) { b.Full = b.Life; for (var i = 0; i < 40 && _b[_next].Life > 0 && !_b[_next].Stay; i++) _next = (_next + 1) % Max; _b[_next] = b; _next = (_next + 1) % Max; }

	/// <summary>`dir` may be zero for all directions</summary>
	public void Sparks(Vector3 at, Vector3 dir, int n, Color c, float speed = 7, float glow = 5, float size = 0.06f) { for (var i = 0; i < n; i++) Add(new() { At = at, V = dir * speed * R(0.3f, 1) + new Vector3(R(-1, 1), R(-0.2f, 1), R(-1, 1)) * speed * 0.5f, C = c, Glow = glow, Size = size * R(0.6f, 1.2f), Fall = 14, Life = R(0.15f, 0.45f) }); }
	/// <summary>blood or ichor; every drop leaves its mark where it lands</summary>
	public void Goo(Vector3 at, Vector3 dir, int n, bool red = false) { for (var i = 0; i < n; i++) Add(new() { At = at, V = dir * R(1, 6) + new Vector3(R(-2, 2), R(1, 5), R(-2, 2)), C = red ? new Color(0.34f, 0.008f, 0.012f) * R(0.6f, 1.2f) : (i % 3 == 0 ? new(0.16f, 0.09f, 0.3f) : new(0.02f, 0.32f, 0.27f)), Glow = red || i % 3 == 0 ? 0 : 0.2f, Wet = red ? 3 : 1, Size = R(0.05f, 0.14f), Fall = 18, Life = R(0.4f, 0.9f) }); }
	public void Splinters(Vector3 at, int n, Color[] c, float speed = 5) { for (var i = 0; i < n; i++) Add(new() { At = at + new Vector3(R(-0.3f, 0.3f), R(-0.3f, 0.5f), R(-0.3f, 0.3f)), V = new Vector3(R(-1, 1), R(0.3f, 1.4f), R(-1, 1)) * speed, C = c[_r.Next(c.Length)] * R(0.6f, 1.1f), Size = R(0.07f, 0.24f), Fall = 16, Life = R(25, 45), Turn = R(0, 6), Stay = true }); }
	/// <summary>what is left of somebody: lumps that stay, and drip on the way</summary>
	public void Gibs(Vector3 at, Vector3 dir, int n, bool red)
	{
		Color[] c = red ? [new(0.3f, 0.02f, 0.025f), new(0.22f, 0.01f, 0.02f), new(0.42f, 0.1f, 0.09f), new(0.68f, 0.6f, 0.48f)] : [new(0.05f, 0.14f, 0.13f), new(0.12f, 0.08f, 0.2f), new(0.2f, 0.3f, 0.26f)];
		for (var i = 0; i < n; i++) Add(new() { At = at + new Vector3(R(-0.25f, 0.25f), R(-0.6f, 0.5f), R(-0.25f, 0.25f)), V = dir * R(1, 6.5f) + new Vector3(R(-2.6f, 2.6f), R(1.5f, 6), R(-2.6f, 2.6f)), C = c[_r.Next(c.Length)] * R(0.7f, 1.1f), Size = R(0.08f, 0.23f), Fall = 17, Life = R(50, 80), Turn = R(0, 6), Stay = true, Wet = red ? 3 : 1 });
	}
	public void Mote(Vector3 at, Color c) => Add(new() { At = at, V = new(R(-0.2f, 0.2f), R(0.05f, 0.35f), R(-0.2f, 0.2f)), C = c, Glow = 1.6f, Size = 0.036f, Life = R(2, 5) });

	public void Tick(float dt)
	{
		for (var i = 0; i < Max; i++)
		{
			ref var b = ref _b[i]; var o = i * 20; if (b.Life <= 0) { if (_buffer[o] != 0 || _buffer[o + 5] != 0) Array.Clear(_buffer, o, 20); continue; }
			if (b.Wet > 0 && b.Stay && b.V.LengthSquared() > 4 && _r.NextSingle() < dt * 14) Game.World.Stains.Add(new(b.At.X, b.At.Z), 0.16f, b.Wet, 0.7f);
			b.Life -= dt; b.V.Y -= b.Fall * dt; var n = b.At + b.V * dt;
			if (b.V != Vector3.Zero)
			{
				var tile = new Core.Cell(Mathf.FloorToInt(n.X), Mathf.FloorToInt(n.Z)); var floor = Game.Lab.Open(tile) ? Game.Lab.Ground(n.X, n.Z) : 99; if (b.Fall > 0 && (n.Y < floor - 0.3f || n.Y > Game.Lab.Ceil(tile))) { if (b.Wet > 0 && _r.NextSingle() < 0.7f && Game.World.Splats.Throw(new(b.At.X, b.At.Z), new(b.V.X, b.V.Z), n.Y, b.Size * R(0.9f, 1.7f), b.Wet == 3, 0.6f) && !b.Stay) { b.Life = 0; continue; } b.V.X *= -0.4f; b.V.Z *= -0.4f; n = b.At; floor = Game.Lab.Ground(n.X, n.Z); }
				if (n.Y < floor + b.Size * 0.4f && b.Fall > 0) { if (b.Wet > 0 && b.V.Y < -1.2f) Game.World.Stains.Add(new(n.X, n.Z), b.Size * R(1.2f, 2.6f), b.Wet, 0.95f); n.Y = floor + b.Size * 0.4f; b.V = new(b.V.X * 0.5f, -b.V.Y * 0.35f, b.V.Z * 0.5f); if (b.V.LengthSquared() < 0.3f) b.V = Vector3.Zero; if (!b.Stay) b.Life = Math.Min(b.Life, 0.25f); }
				if (b.V == Vector3.Zero) b.Fall = 0; b.At = n;
			}
			var s = b.Size * Mathf.Min(1, b.Life / Math.Min(b.Full, 1) * 1.5f); if (Game.View.First && !b.Stay) s *= Mathf.Clamp((b.At.DistanceTo(Game.Hero.Eye) - 0.2f) / 2.2f, 0, 1); // or a spark before the eye fills the picture
			 float c = Mathf.Cos(b.Turn) * s, d = Mathf.Sin(b.Turn) * s;
			_buffer[o] = c; _buffer[o + 1] = 0; _buffer[o + 2] = d; _buffer[o + 3] = b.At.X; _buffer[o + 4] = 0; _buffer[o + 5] = s; _buffer[o + 6] = 0; _buffer[o + 7] = b.At.Y; _buffer[o + 8] = -d; _buffer[o + 9] = 0; _buffer[o + 10] = c; _buffer[o + 11] = b.At.Z;
			_buffer[o + 12] = b.C.R; _buffer[o + 13] = b.C.G; _buffer[o + 14] = b.C.B; _buffer[o + 15] = 1; _buffer[o + 16] = b.Glow;
		}
		RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _buffer);
	}
}
