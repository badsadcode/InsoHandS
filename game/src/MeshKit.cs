using Godot;
namespace InsoHandS;

/// <summary>
/// Builds small hard-edged models in code. Colour, roughness, metal and glow sit in the vertices (see gear.gdshader),
/// so that everything in the laboratory shares one material.
/// </summary>
public sealed class MeshKit
{
	private readonly List<Vector3> _v = [], _n = []; private readonly List<Color> _c = []; private readonly List<Vector2> _uv = [], _uv2 = []; private readonly List<int> _i = [];
	public Transform3D At = Transform3D.Identity;
	public Color Tint = Colors.White; public float Rough = 0.5f, Metal, Glow, Mode;
	public bool Empty => _v.Count == 0;

	public MeshKit Paint(Color c, float rough = 0.5f, float metal = 0, float glow = 0, float mode = 0) { Tint = c; Rough = rough; Metal = metal; Glow = glow; Mode = mode; return this; }

	public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3? normal = null)
	{
		var n = (At.Basis * (normal ?? (b - a).Cross(d - a))).Normalized(); var k = _v.Count;
		var corner = 0; foreach (var p in (Vector3[])[a, b, c, d]) { _v.Add(At * p); _n.Add(n); _c.Add(Tint); _uv.Add(Mode is 1 or 5 ? new(corner is 1 or 2 ? 1 : 0, corner < 2 ? 1 : 0) : new(Rough, Metal)); corner++; _uv2.Add(new(Glow, Mode)); } // screens and doors need to know where on the face they are
		// Godot draws clockwise triangles
		if ((_v[k + 1] - _v[k]).Cross(_v[k + 3] - _v[k]).Dot(n) > 0) _i.AddRange([k, k + 2, k + 1, k, k + 3, k + 2]); else _i.AddRange([k, k + 1, k + 2, k, k + 2, k + 3]);
	}

	/// <summary>a box that stands on `foot`, with its upper edges cut off by `bevel`</summary>
	public MeshKit Box(Vector3 foot, Vector3 size, float bevel = 0)
	{
		float x = size.X / 2, z = size.Z / 2, y = size.Y - bevel, b = bevel; Vector3 P(float px, float py, float pz) => foot + new Vector3(px, py, pz);
		Quad(P(-x, 0, z), P(x, 0, z), P(x, y, z), P(-x, y, z), Vector3.Back); Quad(P(x, 0, -z), P(-x, 0, -z), P(-x, y, -z), P(x, y, -z), Vector3.Forward);
		Quad(P(x, 0, z), P(x, 0, -z), P(x, y, -z), P(x, y, z), Vector3.Right); Quad(P(-x, 0, -z), P(-x, 0, z), P(-x, y, z), P(-x, y, -z), Vector3.Left);
		Quad(P(-x + b, size.Y, z - b), P(x - b, size.Y, z - b), P(x - b, size.Y, -z + b), P(-x + b, size.Y, -z + b), Vector3.Up);
		if (b > 0)
		{
			Quad(P(-x, y, z), P(x, y, z), P(x - b, size.Y, z - b), P(-x + b, size.Y, z - b), new(0, 1, 1)); Quad(P(x, y, -z), P(-x, y, -z), P(-x + b, size.Y, -z + b), P(x - b, size.Y, -z + b), new(0, 1, -1));
			Quad(P(x, y, z), P(x, y, -z), P(x - b, size.Y, -z + b), P(x - b, size.Y, z - b), new(1, 1, 0)); Quad(P(-x, y, -z), P(-x, y, z), P(-x + b, size.Y, z - b), P(-x + b, size.Y, -z + b), new(-1, 1, 0));
		}
		return this;
	}

	/// <summary>upright, from radius r0 at the bottom to r1 at the top</summary>
	public MeshKit Tube(Vector3 foot, float r0, float r1, float height, int sides = 10, bool lid = true)
	{
		Vector3 P(int i, float r, float y) { var a = i * Mathf.Tau / sides; return foot + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
		for (var i = 0; i < sides; i++)
		{
			var m = (i + 0.5f) * Mathf.Tau / sides; Quad(P(i, r0, 0), P(i + 1, r0, 0), P(i + 1, r1, height), P(i, r1, height), new Vector3(Mathf.Cos(m), (r0 - r1) / Mathf.Max(height, 0.01f), Mathf.Sin(m)));
			if (lid && r1 > 0.001f) Quad(foot + Vector3.Up * height, P(i, r1, height), P(i + 1, r1, height), foot + Vector3.Up * height + new Vector3(0, 0, 0.0001f), Vector3.Up);
		}
		return this;
	}

	public ArrayMesh Mesh(params Material[] materials) { var m = new ArrayMesh(); AddTo(m, materials[0]); return m; }
	public void AddTo(ArrayMesh mesh, Material material)
	{
		if (Empty) return;
		var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
		a[(int)Godot.Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = _c.ToArray();
		a[(int)Godot.Mesh.ArrayType.TexUV] = _uv.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV2] = _uv2.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = _i.ToArray();
		mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
	}
}
