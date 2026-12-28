using Godot;
namespace InsoHandS;

/// <summary>Drawn marks that lie on floors and walls: hand prints, trails, scorch marks, cracks. The newest ones stay, the oldest make room.</summary>
public partial class Marks : Node3D
{
	private const int Most = 90; private readonly Queue<Node> _new = []; private int _n;
	private static readonly Dictionary<string, ShaderMaterial> Looks = [];
	private static ShaderMaterial Look(string sheet)
	{
		if (Looks.TryGetValue(sheet, out var m)) return m; m = new() { Shader = GD.Load<Shader>("res://shaders/mark.gdshader") }; var (frames, rough, tint) = sheet switch { "blood_hand" => (2f, 0.12f, new Vector3(0.6f, 0.4f, 0.4f)), "blood_drag" => (1, 0.12f, new(0.5f, 0.35f, 0.35f)), "burn_mark" => (2, 0.95f, new(0.25f, 0.25f, 0.28f)), _ => (4, 0.9f, new(0.3f, 0.3f, 0.3f)) };
		m.SetShaderParameter("sheet", Art.Tex(sheet + "_color")); m.SetShaderParameter("frames", frames); m.SetShaderParameter("rough", rough); m.SetShaderParameter("tint", tint); return Looks[sheet] = m;
	}
	private MeshInstance3D Put(string sheet, int frame, Mesh mesh, bool stays) { var n = new MeshInstance3D { Mesh = mesh, MaterialOverride = Look(sheet), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(n); n.SetInstanceShaderParameter("frame", (float)frame); if (!stays) { _new.Enqueue(n); if (_new.Count > Most) _new.Dequeue().QueueFree(); } return n; }
	/// <summary>`turn` 0: the right side of the picture points east</summary>
	public void Floor(string sheet, int frame, Vector3 at, Vector2 size, float turn, bool stays = true) { var n = Put(sheet, frame, new PlaneMesh { Size = size }, stays); n.Position = at + Vector3.Up * (0.006f + _n++ % 12 * 0.0008f); n.Rotation = new(0, turn, 0); }
	public void Wall(string sheet, int frame, Vector3 at, Vector2 size, Vector3 normal) { var n = Put(sheet, frame, new QuadMesh { Size = size }, true); n.Position = at; n.Rotation = new(0, Mathf.Atan2(normal.X, normal.Z), 0); }
}
