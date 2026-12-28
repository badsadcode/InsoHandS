using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>Turns a <see cref="Lab"/> into something to look at: floor, walls, lights and doors. Furniture and monsters are actors, see Game.cs.</summary>
public partial class LabWorld : Node3D
{
	public Lab Lab = null!; public Stains Stains = null!; public Splats Splats = null!; public Marks Marks = null!;
	private const float High = 2.5f, Low = 0.5f;
	private sealed class Lamp { public Light3D Node = null!; public float Energy, Flicker, Phase, Spin; public bool Shadow; public Room? Room; }
	private sealed class Gate { public Door Door = null!; public Node3D Left = null!, Right = null!; public OmniLight3D Light = null!; public float Open; public bool Locked; public Vector2 At; }
	private readonly ShaderMaterial _void = new() { Shader = GD.Load<Shader>("res://shaders/void.gdshader") }; private ShaderMaterial _surface = null!;
	private readonly List<Lamp> _lamps = []; private readonly List<Gate> _gates = []; private float _time;

	public static LabWorld Create(Lab lab, Rng rng)
	{
		var w = new LabWorld { Lab = lab, Name = "Lab", Stains = new Stains(lab, rng) }; w.AddChild(w.Splats = new Splats { World = w }); w.AddChild(w.Marks = new Marks()); w.Wire(rng); w.Lights(rng); w.Surfaces(); w.Doors(); w.Ways(); w.Story(rng); Fittings.Build(lab, new Rng((ulong)(lab.Rooms[0].X * 7919 + lab.Rooms[1].Y)), w._inside, w); return w;
	}

	// tint and floor style of a room
	private static (Color Floor, Color Wall, int Style, Color Light, float Energy) Look(RoomKind? k) => k switch
	{
		RoomKind.Airlock => (new(0.5f, 0.55f, 0.56f), new(0.5f, 0.58f, 0.58f), 0, new(0.85f, 0.95f, 1f), 2.6f), RoomKind.BioLab => (new(0.46f, 0.55f, 0.54f), new(0.42f, 0.56f, 0.55f), 0, new(0.55f, 1f, 0.82f), 2.2f),
		RoomKind.Servers => (new(0.2f, 0.23f, 0.29f), new(0.2f, 0.25f, 0.34f), 2, new(0.35f, 0.45f, 1f), 2.6f), RoomKind.Containment => (new(0.3f, 0.35f, 0.33f), new(0.27f, 0.36f, 0.31f), 2, new(0.25f, 1f, 0.62f), 2f),
		RoomKind.ChemStore => (new(0.42f, 0.38f, 0.3f), new(0.44f, 0.4f, 0.32f), 0, new(1f, 0.75f, 0.4f), 2.4f), RoomKind.Surgery => (new(0.56f, 0.62f, 0.6f), new(0.45f, 0.6f, 0.56f), 1, new(0.95f, 1f, 0.95f), 2.6f),
		RoomKind.Armoury => (new(0.27f, 0.27f, 0.28f), new(0.34f, 0.31f, 0.29f), 2, new(1f, 0.55f, 0.3f), 2.4f), RoomKind.PatientZero => (new(0.24f, 0.22f, 0.27f), new(0.26f, 0.2f, 0.27f), 2, new(0.6f, 0.5f, 1f), 3f),
		RoomKind.Atrium => (new(0.42f, 0.5f, 0.52f), new(0.4f, 0.5f, 0.53f), 0, new(0.7f, 0.9f, 1f), 3), RoomKind.Reactor => (new(0.26f, 0.3f, 0.3f), new(0.25f, 0.32f, 0.33f), 2, new(0.4f, 1f, 0.75f), 3), RoomKind.LoadingBay => (new(0.34f, 0.33f, 0.3f), new(0.36f, 0.35f, 0.31f), 3, new(1f, 0.78f, 0.45f), 3),
		RoomKind.Hydroponics => (new(0.3f, 0.42f, 0.33f), new(0.32f, 0.46f, 0.36f), 0, new(0.8f, 0.45f, 1f), 3), RoomKind.Canteen => (new(0.5f, 0.52f, 0.46f), new(0.5f, 0.5f, 0.42f), 1, new(1f, 0.9f, 0.7f), 3),
		_ => (new(0.25f, 0.27f, 0.29f), new(0.27f, 0.31f, 0.33f), 3, new(1f, 0.3f, 0.18f), 1.6f),
	};
	/// <summary>Corridors were built at different times: raw concrete, steel plates, tiles like in the rooms. It changes on the lines where the ribs stand.</summary>
	private static (Color Floor, Color Wall, int Style, Color Light, float Energy) Zone(Cell c) { var h = (uint)(c.X / 24 * 73856093 ^ c.Y / 24 * 19349663) * 2654435761u >> 16; return (h % 5) switch { 0 or 1 => Look(null), 2 => (new(0.24f, 0.28f, 0.31f), new(0.24f, 0.29f, 0.33f), 2, default, 0), 3 => (new(0.4f, 0.46f, 0.45f), new(0.36f, 0.46f, 0.45f), 0, default, 0), _ => (new(0.34f, 0.3f, 0.25f), new(0.37f, 0.32f, 0.26f), 2, default, 0) }; }
	private Room? Near(Cell c) { foreach (var r in Lab.Rooms) if (c.X >= r.X - 1 && c.Y >= r.Y - 1 && c.X <= r.X + r.W && c.Y <= r.Y + r.H) return r; return null; }

	/// <summary>
	/// Seen from above, a wall that has floor behind it is cut off low, or one could not see who stands there. Gives the height of its top;
	/// in first person every wall goes up to the ceiling instead.
	/// </summary>
	private (float Top, bool Low) Cut(Cell c)
	{
		for (var i = 1; i <= 2; i++) { var n = c + new Cell(0, -i); if (Lab.Open(n)) return (Under(n) + Low, true); }
		var floor = -99f; for (var i = 0; i < 9; i++) { var n = c + new Cell(i % 3 - 1, i / 3 - 1); if (Lab.Open(n)) floor = Mathf.Max(floor, Under(n)); } return (floor + High, false);
	}
	public bool CutLow(Cell c) => Cut(c).Low;
	/// <summary>the floor that does not move: the bottom of the shaft where there is a lift</summary>
	private float Under(Cell c) => Lab.LiftAt(c)?.Low ?? Lab.Floor(c);
	private MeshInstance3D _above = null!, _inside = null!;
	/// <summary>the view from above and first person show two different buildings; the rules are the same</summary>
	public bool Inside { set { _above.Visible = !value; _inside.Visible = value; Splats.Above = !value; } }

	/// <summary>One quad per tile and side. `inside`: walls up to the ceiling, and ceilings.</summary>
	private ArrayMesh Building(bool inside)
	{
		var k = new MeshKit(); var up = Vector3.Up; const int Top = 0, Wall = 1, Ground = 2, Ceiling = 3, Nothing = 4; const float Deep = -4.4f; var here = new Cell();
		void Paint(Room? r, int kind, float floor) { var look = r == null ? Zone(here) : Look(r.Kind); var power = r == null ? 0 : _power[r] switch { Power.Lit => 1, Power.Flicker => 0.3f, _ => 0 }; k.Paint((kind == Wall ? look.Wall : look.Floor) with { A = power }, kind, look.Style, floor); }
		// the side `s` of tile c, seen from inside the tile, between two heights
		void Side(int x, int y, Cell s, float from, float to, float a = 0, float b = 1) { if (to - from < 0.01f) return; Vector3 p = s.X != 0 ? new(x + (s.X > 0 ? 1 : 0), 0, y + a) : new(x + a, 0, y + (s.Y > 0 ? 1 : 0)), q = s.X != 0 ? new(p.X, 0, y + b) : new(x + b, 0, p.Z); k.Quad(p + up * from, q + up * from, q + up * to, p + up * to, new(-s.X, 0, -s.Y)); }
		for (var y = 0; y < Lab.Height; y++) for (var x = 0; x < Lab.Width; x++)
			{
				var c = new Cell(x, y); here = c; var t = Lab[c]; if (t == Tile.Void) continue; Vector3 a = new(x, 0, y), b = new(x + 1, 0, y), d = new(x, 0, y + 1), e = new(x + 1, 0, y + 1);
				if (t == Tile.Wall)
				{
					if (inside) continue; var top = Cut(c).Top; k.Paint(Colors.White, Top); k.Quad(a + up * top, b + up * top, e + up * top, d + up * top, up);
					foreach (var s in Cell.Sides) { var n = c + s; if (Lab[n] == Tile.Void) { if (s.Y <= 0) continue; k.Paint(Colors.White, Nothing); Side(n.X, n.Y, s * -1, Deep, top); } else if (Lab[n] == Tile.Wall) { var from = Cut(n).Top; Paint(Near(c), Wall, from); Side(n.X, n.Y, s * -1, from, top); } else { var f = Under(n); Paint(Lab.RoomAt(n), Wall, f); Side(n.X, n.Y, s * -1, f, top); } }
					continue;
				}
				var room = Lab.RoomAt(c); float floor = Under(c), ceil = Lab.Ceil(c); Paint(room, Ground, floor); var ramp = Lab.RampAt(c);
				if (ramp is not { } way) k.Quad(a + up * floor, b + up * floor, e + up * floor, d + up * floor, up);
				else for (var i = 0; i < 3; i++) // three steps
					{
						float h = floor + (i + 0.5f) / 6, u = i / 3f, v = (i + 1) / 3f; if (way.X + way.Y < 0) (u, v) = (1 - v, 1 - u); Vector3 p = way.X != 0 ? new(x + u, h, y) : new(x, h, y + u), q = way.X != 0 ? new(x + v, h, y + 1) : new(x + 1, h, y + v);
						Paint(room, Ground, floor); k.Quad(p, new(q.X, h, p.Z), q, new(p.X, h, q.Z), up); var front = way.X + way.Y > 0 ? p : q; Vector3 l = way.X != 0 ? new(front.X, h, y) : new(x, h, front.Z), m = way.X != 0 ? new(front.X, h, y + 1) : new(x + 1, h, front.Z); Paint(room, Top, floor); k.Quad(l - up * (i == 0 ? 0.0834f : 0.1667f), m - up * (i == 0 ? 0.0834f : 0.1667f), m, l, new(-way.X, 0, -way.Y));
					}
				if (inside) { Paint(room, Ceiling, floor); k.Quad(a + up * ceil, b + up * ceil, e + up * ceil, d + up * ceil, -up); }
				foreach (var s in Cell.Sides)
				{
					var n = c + s; if (!Lab.Open(n)) { if (inside) { Paint(room, Wall, floor); Side(x, y, s, floor, ceil); } continue; }
					float other = Under(n); Paint(room ?? Lab.RoomAt(n), Wall, floor); if (inside) Side(x, y, s, Mathf.Max(floor, Lab.Ceil(n)), ceil);
					if (Lab.RampAt(n) is not { } go) Side(x, y, s, floor, other);
					else if (go == s * -1) Side(x, y, s, floor, other + 0.5f); else if (go == s) Side(x, y, s, floor, other);
					else if (other >= floor && !(ramp == go && other == floor)) for (var i = 0; i < 3; i++) { float u = i / 3f, v = (i + 1) / 3f; if (go.X + go.Y < 0) (u, v) = (1 - v, 1 - u); Side(x, y, s, floor, other + (i + 0.5f) / 6, u, v); }
				}
			}
		return k.Mesh(_surface);
	}
	private void Surfaces()
	{
		var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/surface.gdshader") }; m.SetShaderParameter("stains", Stains.Texture); m.SetShaderParameter("lab_size", new Vector2(Lab.Width, Lab.Height)); m.SetShaderParameter("grid", PixelView.PerMetre); _surface = m;
		foreach (var (n, t) in ((string, Texture2DArray)[])[("floor_a", FloorArt.A), ("floor_b", FloorArt.B), ("wall_a", WallArt.A), ("wall_b", WallArt.B)]) m.SetShaderParameter(n, t);
		_above = new MeshInstance3D { Mesh = Building(false), Name = "Above", CastShadow = GeometryInstance3D.ShadowCastingSetting.DoubleSided }; _above.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(Lab.Width + 70, Lab.Height + 70), Material = _void }, Position = new(Lab.Width / 2f, -4.4f, Lab.Height / 2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "Void" }); AddChild(_above);
		_inside = new MeshInstance3D { Mesh = Building(true), Name = "Inside", CastShadow = GeometryInstance3D.ShadowCastingSetting.DoubleSided, Visible = false }; AddChild(_inside);
		var k = new MeshKit(); foreach (var (at, c, size) in _fixtures) { k.Paint(new(0.1f, 0.11f, 0.12f), 0.5f, 0.6f).Box(at + up(0.02f), new(size + 0.12f, 0.1f, 0.42f)); k.Paint(c, 0.4f, 0, 2.2f, 0).Box(at, new(size, 0.03f, 0.3f)); } _inside.AddChild(new MeshInstance3D { Mesh = k.Mesh(LabKit.Material), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = !k.Empty });
		static Vector3 up(float h) => Vector3.Up * h;
	}
	private static readonly (Texture2DArray A, Texture2DArray B) FloorArt = Art.Pack(Art.Floors, 128, 128), WallArt = Art.Pack(Art.Walls, 64, 80);
	/// <summary>what the lamps hang in; only seen from below</summary>
	private readonly List<(Vector3 At, Color C, float Size)> _fixtures = [];

	/// <summary>What is left of the power supply in a room. Light is what the hero has least of, so most rooms get little.</summary>
	private enum Power { Lit, Flicker, Alarm, Dead }
	private readonly Dictionary<Room, Power> _power = [];
	private void Wire(Rng rng) { foreach (var r in Lab.Rooms) { var u = rng.Unit(); _power[r] = r.Kind switch { RoomKind.Airlock => Power.Lit, RoomKind.PatientZero => Power.Lit, _ => u < 0.16f ? Power.Lit : u < 0.42f ? Power.Flicker : u < 0.66f ? Power.Alarm : Power.Dead }; } }

	private Lamp Add(Light3D l, Vector3 at, Color c, float energy, float flicker, Room? room, float fog)
	{
		l.Position = at; l.LightColor = c; l.LightEnergy = energy; l.LightVolumetricFogEnergy = fog; l.LightSpecular = 0.6f; l.ShadowBias = 0.05f; l.ShadowBlur = 0.6f; AddChild(l); var lamp = new Lamp { Node = l, Energy = energy, Flicker = flicker, Phase = at.X * 7 + at.Z * 3, Shadow = l.ShadowEnabled, Room = room }; _lamps.Add(lamp); return lamp;
	}
	/// <summary>a cone from the ceiling: a pool of light with a hard edge, and long shadows out of it</summary>
	private void Cone(Vector3 at, Color c, float energy, float angle, float flicker, Room room) { _fixtures.Add((at with { Y = room.Base + room.Tall - 0.12f }, flicker >= 1 ? c * 0.4f : c, 1.1f)); Add(new SpotLight3D { SpotRange = room.Tall + 3, SpotAngle = angle, SpotAngleAttenuation = 0.5f, SpotAttenuation = 0.8f, ShadowEnabled = true, RotationDegrees = new(-90, 0, 0) }, at, c, energy, flicker, room, 1.1f); }

	private void Lights(Rng rng)
	{
		foreach (var r in Lab.Rooms)
		{
			var look = Look(r.Kind); var power = _power[r]; var mid = new Vector3(r.X + r.W / 2f, r.Base, r.Y + r.H / 2f); var high = r.Base + r.Tall - 0.3f; int nx = Math.Max(1, r.W / 8), ny = r.H >= 14 ? 2 : 1;
			if (r.Kind == RoomKind.PatientZero) for (var i = 0; i < 4; i++) Cone(new(r.X + r.W * (i % 2 == 0 ? 0.24f : 0.76f), high, r.Y + r.H * (i < 2 ? 0.27f : 0.73f)), look.Light, 7, 33, i == 1 ? 1 : 0, r);
			else for (var j = 0; j < ny; j++) for (var i = 0; i < nx; i++) // in a hall some of the lamps still work, in a small room all or none
					{
						var on = r.Hall ? rng.Unit() switch { < 0.42f => Power.Lit, < 0.62f => Power.Flicker, _ => Power.Dead } : power; if (on is not (Power.Lit or Power.Flicker)) continue;
						var at = new Vector3(r.X + r.W * (i + rng.Range(0.35f, 0.65f)) / nx, high, r.Y + r.H * (j + rng.Range(0.35f, 0.65f)) / ny); if (Lab[new Cell((int)at.X, (int)at.Z)] == Tile.Wall) continue; Cone(at, look.Light, (on == Power.Lit ? 7 : 6) * (r.Hall ? 1.3f : 1), on == Power.Lit ? 44 : 33, on == Power.Flicker ? 1 : 0, r);
					}
			if (power == Power.Alarm && r.Kind != RoomKind.PatientZero) Add(new SpotLight3D { SpotRange = 11, SpotAngle = 27, SpotAngleAttenuation = 0.6f, SpotAttenuation = 0.7f, ShadowEnabled = true, RotationOrder = EulerOrder.Yxz }, mid + Vector3.Up * 2.4f, new(1f, 0.12f, 0.05f), 9, 0, r, 2.2f).Spin = rng.Chance(0.5f) ? 2.1f : -2.1f;
			if (r.HasNest) Add(new OmniLight3D { OmniRange = 5, OmniAttenuation = 1.3f, ShadowEnabled = true }, new(r.Middle.X + 0.5f, Lab.Floor(r.Middle) + 1.9f, r.Middle.Y + 0.5f), Eldritch.Glow, 1.5f, 0.5f, r, 1.4f);
			foreach (var g in Lab.Gear.Where(g => g.Kind == GearKind.Core && r.Holds(g.At))) Add(new OmniLight3D { OmniRange = 11, OmniAttenuation = 1.2f }, new(g.At.X + 2, Lab.Floor(g.At) + 3.9f, g.At.Y + 2), Eldritch.Glow, 2.6f, 0.6f, r, 1.6f);
		}
		// emergency lights along the corridors, those that are left
		var last = new List<Vector2>();
		for (var y = 0; y < Lab.Height; y++) for (var x = 0; x < Lab.Width; x++)
			{
				var c = new Cell(x, y); if (Lab[c] != Tile.Floor || Lab.RoomAt(c) != null || Lab[c + new Cell(0, -1)] != Tile.Wall && Lab[c + new Cell(-1, 0)] != Tile.Wall) continue;
				var p = new Vector2(x + 0.5f, y + 0.5f); if (last.Any(o => o.DistanceTo(p) < 8.5f)) continue; last.Add(p); if (rng.Chance(0.4f)) continue;
				var warm = rng.Chance(0.5f); var tint = warm ? new Color(1f, 0.25f, 0.1f) : new(0.25f, 0.9f, 0.8f); var ceil = Lab.Ceil(c); Add(new OmniLight3D { OmniRange = 3.8f, OmniAttenuation = 1.4f, ShadowEnabled = true }, new(p.X, Mathf.Min(ceil - 0.35f, Under(c) + 2.4f), p.Y), tint, 1.4f, rng.Chance(0.4f) ? 1 : 0, null, 1); _fixtures.Add((new(p.X, ceil - 0.12f, p.Y), tint * 0.6f, 0.3f));
			}
	}

	/// <summary>ladders, and the platforms of the lifts</summary>
	private void Ways()
	{
		foreach (var w in Lab.Ways.Where(w => w.Kind == WayKind.Ladder))
		{
			var k = new MeshKit(); var h = w.High - w.Low; k.Paint(new(0.75f, 0.5f, 0.08f), 0.4f, 0.3f); foreach (var x in (float[])[-0.36f, 0.36f]) k.Box(new(x, 0, 0), new(0.07f, h + 0.9f, 0.07f)); for (var y = 0.3f; y < h + 0.1f; y += 0.33f) k.Box(new(0, y, 0), new(0.72f, 0.05f, 0.05f));
			AddChild(new MeshInstance3D { Mesh = k.Mesh(LabKit.Material), Position = new(w.At.X + 0.5f + w.Up.X * 0.42f, w.Low, w.At.Y + 0.5f + w.Up.Y * 0.42f), Rotation = new(0, w.Up.X != 0 ? Mathf.Pi / 2 : 0, 0) }); _lamps.Add(Work(new(w.At.X + 0.5f, w.High + 1.6f, w.At.Y + 0.5f)));
		}
		foreach (var l in Lab.Lifts)
		{
			var k = new MeshKit(); k.Paint(new(0.36f, 0.39f, 0.42f), 0.4f, 0.7f).Box(new(0, -0.14f, 0), new(2.94f, 0.15f, 2.94f)); foreach (var s in (float[])[-1.4f, 1.4f]) { k.Paint(new(0.85f, 0.55f, 0.06f), 0.5f).Box(new(s, 0.005f, 0), new(0.12f, 0.02f, 2.9f)).Box(new(0, 0.005f, s), new(2.9f, 0.02f, 0.12f)); } k.Paint(Eldritch.Glow, 0.4f, 0, 1.6f, 3).Box(new(0, 0.004f, 0), new(0.5f, 0.02f, 0.5f));
			var n = new MeshInstance3D { Mesh = k.Mesh(LabKit.Material) }; AddChild(n); _platforms.Add((l, n)); _lamps.Add(Work(new(l.Middle.X + 0.5f, l.High + 2.2f, l.Middle.Y + 0.5f)));
		}
	}
	private readonly List<(Lift Lift, Node3D Node)> _platforms = [];
	private Lamp Work(Vector3 at) { var l = new OmniLight3D { Position = at, OmniRange = 5.5f, OmniAttenuation = 1.2f, LightColor = new(1f, 0.72f, 0.35f), LightVolumetricFogEnergy = 0.8f, LightSpecular = 0.6f }; AddChild(l); return new Lamp { Node = l, Energy = 1.6f, Flicker = 0.2f, Phase = at.X }; }

	/// <summary>Signs that somebody tried to leave: hands on the walls beside the doors, and trails across them.</summary>
	private void Story(Rng rng)
	{
		foreach (var d in Lab.Doors)
		{
			var into = d.Out * -1; Vector2 mid = new(d.Middle.X + 0.5f, d.Middle.Y + 0.5f), o = new(into.X, into.Y); if (Lab.Rooms[d.Room].Kind == RoomKind.Airlock) continue; var h = Lab.Floor(d.Middle);
			if (rng.Chance(0.4f)) for (var i = 0; i < 3; i++) { var p = mid + o * (i * 2 - 1.5f); var c = new Cell(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y)); if (Lab.Open(c) && Mathf.Abs(Lab.Floor(c) - h) < 0.01f && Lab.LiftAt(c) == null) Marks.Floor("blood_drag", 0, new(p.X, h, p.Y), new(2, 0.75f), Mathf.Atan2(-o.Y, o.X)); }
			if (rng.Chance(0.5f)) { var side = d.Along * (rng.Chance(0.5f) ? 2 : -2); var c = d.Middle + side; var n = into; if (Lab[c] == Tile.Wall && Lab.Open(c + n)) Marks.Wall("blood_hand", rng.Int(0, 1), new(c.X + 0.5f + n.X * 0.515f, Lab.Floor(c + n) + rng.Range(1.1f, 1.5f), c.Y + 0.5f + n.Y * 0.515f), new(0.5f, 0.625f), new(n.X, 0, n.Y)); }
		}
	}

	private void Doors()
	{
		var panel = new MeshKit(); panel.Paint(Colors.White, 0.35f, 0.7f, 0, 5).Box(Vector3.Zero, new(1.5f, 2.3f, 0.2f)); var mesh = panel.Mesh(LabKit.Material);
		var frame = new MeshKit(); frame.Paint(new(0.12f, 0.13f, 0.15f, 0.5f), 0.4f, 0.4f); foreach (var x in (float[])[-1.56f, 1.56f]) frame.Box(new(x, 0, 0), new(0.14f, 2.3f, 1.04f)); var posts = frame.Mesh(LabKit.Material);
		foreach (var d in Lab.Doors)
		{
			var node = new Node3D { Position = new(d.Middle.X + 0.5f, Lab.Floor(d.Middle), d.Middle.Y + 0.5f), Rotation = new(0, d.Out.X != 0 ? Mathf.Pi / 2 : 0, 0) }; AddChild(node); node.AddChild(new MeshInstance3D { Mesh = posts });
			var g = new Gate { Door = d, At = new(node.Position.X, node.Position.Z), Left = new MeshInstance3D { Mesh = mesh }, Right = new MeshInstance3D { Mesh = mesh }, Light = new OmniLight3D { Position = new(0, 2.1f, 0), OmniRange = 2.2f, LightEnergy = 0.6f, LightVolumetricFogEnergy = 1 } };
			node.AddChild(g.Left); node.AddChild(g.Right); node.AddChild(g.Light); _gates.Add(g); Shut(g, true);
			if (Lab.Rooms[d.Room].Kind == RoomKind.PatientZero) { g.Locked = true; foreach (var t in d.Tiles) Lab.Block(t, true); }
		}
	}
	private void Shut(Gate g, bool on) { foreach (var t in g.Door.Tiles) Lab.Shut(t, on); }

	public void Unlock() { foreach (var g in _gates.Where(g => g.Locked)) { g.Locked = false; foreach (var t in g.Door.Tiles) Lab.Block(t, false); } }

	public void Update(float dt, Vector2 hero, float z, float dread, IEnumerable<Vector2> others)
	{
		foreach (var m in (ShaderMaterial[])[_surface, _void]) { m.SetShaderParameter("hero", new Vector3(hero.X, z, hero.Y)); m.SetShaderParameter("dread", dread); } RenderingServer.GlobalShaderParameterSet("hero_at", new Vector3(hero.X, z, hero.Y));
		_time += dt; Stains.Update(dt); Splats.Tick(dt); foreach (var (l, n) in _platforms) n.Position = new(l.Middle.X + 0.5f, l.Height, l.Middle.Y + 0.5f);
		foreach (var l in _lamps)
		{
			var d = new Vector2(l.Node.Position.X, l.Node.Position.Z).DistanceTo(hero); l.Node.Visible = d < 26; if (!l.Node.Visible) continue; l.Node.ShadowEnabled = l.Shadow && d < 15;
			var t = _time * 9 + l.Phase; var f = l.Flicker >= 1 ? (Mathf.Sin(t) + Mathf.Sin(t * 2.7f) + Mathf.Sin(t * 0.31f) > 1.1f ? 0.12f : 1) : 1 - l.Flicker * (0.5f + 0.5f * Mathf.Sin(t * 0.25f)); l.Node.LightEnergy = l.Energy * f * (1 - 0.45f * dread); if (l.Spin != 0) l.Node.Rotation = new(-0.3f, _time * l.Spin, 0);
		}
		var near = others.ToList();
		foreach (var g in _gates)
		{
			var want = !g.Locked && (hero.DistanceTo(g.At) < 2.9f || near.Any(o => o.DistanceTo(g.At) < 2.4f)); var was = g.Open; g.Open = Mathf.MoveToward(g.Open, want ? 1 : 0, dt * 5);
			if (was == 0 && g.Open > 0) { Shut(g, false); if (hero.DistanceTo(g.At) < 9) _ = Sfx.Play("door", -8) || Sfx.Play("clank", -16, 0.7f); } else if (was > 0 && g.Open == 0) Shut(g, true);
			g.Left.Position = new(-0.75f - g.Open * 1.42f, 0, 0); g.Right.Position = new(0.75f + g.Open * 1.42f, 0, 0); g.Light.LightColor = g.Locked ? new(1f, 0.12f, 0.08f) : new(0.3f, 1f, 0.55f); g.Light.Visible = hero.DistanceTo(g.At) < 22;
		}
	}
}
