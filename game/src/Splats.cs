using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>
/// Blood on the walls. The newest 300 stay;
/// how it looks and runs down is in blood.gdshader. Blood on the floor is a channel of <see cref="Stains"/>.
/// </summary>
public partial class Splats : MultiMeshInstance3D
{
	private const int Max = 300; private int _next; private float _now; private readonly Random _dice = new(5);
	private readonly ShaderMaterial _look = new() { Shader = GD.Load<Shader>("res://shaders/blood.gdshader") }; public LabWorld World = null!;
	/// <summary>seen from above, blood on a wall that is cut off would hang in the air</summary>
	public bool Above { set => _look.SetShaderParameter("above", value ? 1f : 0f); }
	public override void _Ready()
	{
		Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = _look }, InstanceCount = Max }; CustomAabb = new Aabb(new(-10, -6, -10), new(200, 20, 200)); CastShadow = ShadowCastingSetting.Off;
		_look.SetShaderParameter("red_blots", Art.Tex("blood_splat_color")); _look.SetShaderParameter("ichor_blots", Art.Tex("ichor_splat_color"));
		for (var i = 0; i < Max; i++) Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), Vector3.Down * 5));
	}
	public void Tick(float dt) { _now += dt; _look.SetShaderParameter("now", _now); }

	/// <summary>Throws blood from a place in a direction. If a wall is there within `reach`, it gets a blot of radius r at height y.</summary>
	public bool Throw(Vector2 from, Vector2 dir, float y, float r, bool red, float reach)
	{
		if (dir.LengthSquared() < 0.0001f) return false; dir = dir.Normalized(); var lab = World.Lab; var far = lab.Cast(from.X, from.Y, y, dir.X, dir.Y, 0, reach + 0.05f, true); if (far >= reach) return false;
		static Cell At(Vector2 p) => new(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y)); var p = from + dir * far; Cell here = At(p - dir * 0.02f), wall = At(p + dir * 0.02f), n = new(here.X - wall.X, here.Y - wall.Y);
		if (Math.Abs(n.X) + Math.Abs(n.Y) != 1 || !lab.Open(here) || lab[wall] != Tile.Wall || lab.LiftAt(here) != null || lab.RampAt(here) != null) return false;
		// as wide as it wants, but not round a corner
		var floor = lab.Floor(here); var side = new Cell(n.Y, -n.X); bool Face(int i) => lab[wall + side * i] == Tile.Wall && lab.Open(here + side * i) && lab.Floor(here + side * i) == floor; var along = side.X != 0 ? p.X - wall.X : p.Y - wall.Y; if (side.X + side.Y < 0) along = 1 - along;
		var left = along; var right = 1 - along; for (var i = 1; i < 4 && left < r * 2.1f && Face(-i); i++) left++; for (var i = 1; i < 4 && right < r * 2.1f && Face(i); i++) right++;
		var half = Mathf.Min(r * 2.1f, Mathf.Min(left, right)); if (half < 0.08f) return false; var high = Mathf.Min(lab.Ceil(here) - floor, 3); var at = Mathf.Clamp(y - floor, 0.2f, high - 0.3f); var off = 0.012f + _next % 16 * 0.0012f; var normal = new Vector3(n.X, 0, n.Y); var edge = n.X != 0 ? new Vector3(n.X > 0 ? here.X : here.X + 1, 0, p.Y) : new(p.X, 0, n.Y > 0 ? here.Y : here.Y + 1);
		Multimesh.SetInstanceTransform(_next, new Transform3D(new Basis(new Vector3(side.X, 0, side.Y) * half * 2, Vector3.Up * high, normal), edge + normal * off + Vector3.Up * (floor + high / 2)));
		Multimesh.SetInstanceCustomData(_next, new(_dice.NextSingle() * 60, _now, World.CutLow(wall) ? -at : at, red ? r : -r)); _next = (_next + 1) % Max; return true;
	}
}
