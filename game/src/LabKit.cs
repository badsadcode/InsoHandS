using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>What the equipment of the laboratory looks like. Origin on the floor in the middle, front towards +Z.</summary>
public static class LabKit
{
	public static readonly ShaderMaterial Material = Make();
	private static ShaderMaterial Make() { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/gear.gdshader") }; foreach (var (n, t) in ((string, string)[])[("paint", "gear_white_color"), ("steel", "gear_steel_color"), ("plastic", "gear_dark_color"), ("wood", "gear_wood_color"), ("stone", "idol_stone_color"), ("stone_glow", "idol_stone_glow"), ("screens", "screens_color"), ("screens_glow", "screens_glow"), ("door", "door_panel_color"), ("door_metal", "door_panel_metal"), ("door_rough", "door_panel_rough")]) m.SetShaderParameter(n, Art.Tex(t)); return m; }
	public static readonly StandardMaterial3D Glass = new() { AlbedoColor = new(0.55f, 0.95f, 0.9f, 0.16f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.04f, Metallic = 0.1f, MetallicSpecular = 0.9f, RimEnabled = true, Rim = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

	private static readonly Color White = new(0.72f, 0.76f, 0.78f), Steel = new(0.5f, 0.54f, 0.58f), Dark = new(0.09f, 0.1f, 0.12f, 0.5f), Mid = new(0.24f, 0.28f, 0.32f), Teal = new(0.1f, 0.42f, 0.44f),
		Yellow = new(0.86f, 0.58f, 0.07f), Red = new(0.7f, 0.1f, 0.07f), Cyan = new(0.25f, 0.9f, 1f), Acid = new(0.12f, 1f, 0.62f), Amber = new(1f, 0.6f, 0.15f), Wood = new(0.36f, 0.24f, 0.15f, 0.75f);
	/// <summary>what flies about when it breaks</summary>
	public static Color[] Bits(GearKind k) => k switch { GearKind.GasCylinder or GearKind.Barrel => [Yellow, Steel, Dark], GearKind.Tank => [Cyan, Steel, Acid], GearKind.Crate or GearKind.Shelf => [Wood, Mid, White], GearKind.ServerRack => [Dark, Mid, Cyan], GearKind.Idol => [new(0.05f, 0.07f, 0.07f), new(0.1f, 0.14f, 0.14f)], _ => [White, Steel, Mid] };
	/// <summary>how high the body of a living one is, so that its legs know where to start</summary>
	public static float Height(GearKind k) => k switch { GearKind.ServerRack => 1.9f, GearKind.Idol => 2.1f, GearKind.GasCylinder => 1.35f, GearKind.Centrifuge => 0.85f, GearKind.Core => 3.6f, GearKind.Container => 2.4f, GearKind.Locker => 1.9f, _ => 0.95f };

	private static readonly Dictionary<(GearKind, uint), ArrayMesh> Made = [];
	/// <summary>Four looks for each kind; the seed picks one.</summary>
	public static ArrayMesh Get(GearKind kind, uint seed)
	{
		if (Made.TryGetValue((kind, seed % 4), out var m)) return m;
		var k = new MeshKit(); var glass = new MeshKit(); Build(k, glass, kind, new Rng(seed % 4 * 77 + (ulong)kind));
		m = k.Mesh(Material); glass.AddTo(m, Glass); return Made[(kind, seed % 4)] = m;
	}

	private static Vector3 V(float x, float y, float z) => new(x, y, z);

	private static void Build(MeshKit k, MeshKit glass, GearKind kind, Rng r)
	{
		switch (kind)
		{
			case GearKind.Bench: Counter(k, 1.96f, 0.86f); Glassware(k, glass, r, 0.9f, 0.86f); break;
			case GearKind.Island: Counter(k, 2.9f, 0.9f); Glassware(k, glass, r, 1.35f, 0.86f); Glassware(k, glass, r, 1.35f, 0.86f); break;
			case GearKind.Centrifuge:
				k.Paint(White, 0.35f).Box(V(0, 0, 0), V(0.78f, 0.62f, 0.78f), 0.07f); k.Paint(Teal, 0.4f).Box(V(0, 0.1f, 0.36f), V(0.6f, 0.2f, 0.1f));
				k.Paint(Cyan, 0.3f, 0, 2.2f, 1).Box(V(-0.12f, 0.36f, 0.36f), V(0.34f, 0.16f, 0.08f)); k.Paint(Red, 0.3f, 0, 2.5f, 2).Box(V(0.24f, 0.4f, 0.37f), V(0.07f, 0.07f, 0.06f));
				k.Paint(Steel, 0.25f, 0.8f).Tube(V(0, 0.6f, 0), 0.33f, 0.3f, 0.12f, 12); k.Paint(Dark, 0.3f).Tube(V(0, 0.7f, 0), 0.24f, 0.2f, 0.05f, 12);
				for (var i = 0; i < 6; i++) { var a = i * Mathf.Tau / 6; k.Paint(Acid, 0.2f, 0, 1.4f, 3).Box(V(Mathf.Cos(a) * 0.15f, 0.74f, Mathf.Sin(a) * 0.15f), V(0.06f, 0.05f, 0.06f)); }
				break;
			case GearKind.Freezer:
				k.Paint(White, 0.3f).Box(V(0, 0, 0), V(0.9f, 1.95f, 0.8f), 0.04f); k.Paint(Mid, 0.4f).Box(V(0, 0.06f, 0.39f), V(0.8f, 0.7f, 0.05f)).Box(V(0, 0.84f, 0.39f), V(0.8f, 0.96f, 0.05f));
				k.Paint(new(0.4f, 0.75f, 1f), 0.1f, 0, 1.3f, 3).Box(V(-0.06f, 0.94f, 0.4f), V(0.5f, 0.74f, 0.05f)); k.Paint(Steel, 0.2f, 0.9f).Box(V(0.32f, 1.1f, 0.42f), V(0.05f, 0.45f, 0.06f)); k.Paint(Red, 0.4f, 0, 2f, 2).Box(V(0.3f, 1.84f, 0.38f), V(0.1f, 0.05f, 0.05f));
				break;
			case GearKind.ServerRack:
				k.Paint(Dark, 0.35f, 0.5f).Box(V(0, 0, 0), V(0.9f, 2f, 0.86f), 0.03f); var led = r.Pick([Cyan, Acid, Amber]);
				for (var i = 0; i < 9; i++) { k.Paint(Mid, 0.4f, 0.6f).Box(V(0, 0.12f + i * 0.2f, 0.42f), V(0.78f, 0.15f, 0.06f)); k.Paint(led, 0.4f, 0, 3f, 2).Box(V(r.Range(-0.2f, 0.1f), 0.17f + i * 0.2f, 0.45f), V(0.36f, 0.05f, 0.03f)); }
				k.Paint(led, 0.5f, 0, 2f, 2).Box(V(0, 2f, 0), V(0.5f, 0.02f, 0.08f));
				break;
			case GearKind.GasCylinder:
				var body = r.Pick([Yellow, Red, Teal]);
				foreach (var (x, z) in ((float, float)[])[(0, 0.02f)])
				{
					k.Paint(body, 0.32f, 0.3f).Tube(V(x, 0, z), 0.27f, 0.27f, 1.12f, 12, false).Tube(V(x, 1.12f, z), 0.27f, 0.1f, 0.16f, 12); k.Paint(White, 0.5f).Tube(V(x, 0.5f, z), 0.28f, 0.28f, 0.2f, 12, false);
					k.Paint(Dark, 0.5f).Box(V(x, 0.54f, z + 0.27f), V(0.16f, 0.12f, 0.03f)); k.Paint(Steel, 0.2f, 0.9f).Tube(V(x, 1.26f, z), 0.06f, 0.06f, 0.12f, 6).Box(V(x, 1.36f, z), V(0.26f, 0.05f, 0.07f)); k.Paint(Red, 0.3f, 0, 1.6f, 3).Box(V(x + 0.13f, 1.25f, z), V(0.08f, 0.08f, 0.08f));
				}
				break;
			case GearKind.Tank:
				k.Paint(Mid, 0.35f, 0.7f).Tube(V(0, 0, 0), 0.94f, 0.86f, 0.34f, 14).Tube(V(0, 2.1f, 0), 0.86f, 0.7f, 0.22f, 14); k.Paint(Yellow, 0.5f).Tube(V(0, 0.34f, 0), 0.8f, 0.8f, 0.06f, 14);
				var fluid = r.Pick([Acid, Cyan, new Color(1f, 0.35f, 0.6f)]); k.Paint(fluid * 0.25f, 0.1f, 0, 1.3f, 3).Tube(V(0, 0.38f, 0), 0.62f, 0.62f, 0.04f, 14);
				// something inside
				k.Paint(new(0.13f, 0.09f, 0.24f), 0.2f).Box(V(0, 1.2f, 0), V(0.56f, 0.62f, 0.5f), 0.16f).Box(V(0, 1.02f, 0), V(0.42f, 0.22f, 0.38f)); for (var i = 0; i < 7; i++) { var a = i * Mathf.Tau / 7; var low = r.Range(0.44f, 0.72f); k.Box(V(Mathf.Cos(a) * 0.17f, 0.8f, Mathf.Sin(a) * 0.15f), V(0.1f, 0.26f, 0.1f)).Box(V(Mathf.Cos(a) * 0.27f, low, Mathf.Sin(a) * 0.25f), V(0.07f, 0.9f - low, 0.07f)); }
				k.Paint(new(0.75f, 0.8f, 0.6f), 0.1f, 0, 0.4f).Box(V(0, 1.32f, 0.24f), V(0.3f, 0.22f, 0.05f)); k.Paint(new(1f, 0.55f, 0.08f), 0.1f, 0, 2.6f, 3).Box(V(r.Range(-0.05f, 0.05f), 1.35f, 0.27f), V(0.14f, 0.16f, 0.03f)); k.Paint(new(0.01f, 0.01f, 0.01f), 0.1f).Box(V(0, 1.36f, 0.29f), V(0.04f, 0.14f, 0.02f));
				glass.Paint(Colors.White).Tube(V(0, 0.38f, 0), 0.74f, 0.74f, 1.74f, 14, false);
				k.Paint(Dark, 0.4f).Box(V(0, 0.05f, 0.86f), V(0.5f, 0.5f, 0.16f), 0.05f); k.Paint(fluid, 0.4f, 0, 2f, 1).Box(V(0, 0.3f, 0.92f), V(0.36f, 0.16f, 0.06f));
				break;
			case GearKind.Idol: // delivered in a crate without a sender; nobody remembers unpacking it
				k.Paint(Mid, 0.4f, 0.7f).Box(V(0, 0, 0), V(0.96f, 0.14f, 0.96f), 0.03f); k.Paint(Yellow, 0.6f).Box(V(0, 0.06f, 0.48f), V(0.6f, 0.06f, 0.02f)); k.At = new Transform3D(new Basis(Vector3.Up, r.Range(-0.2f, 0.2f)) * new Basis(Vector3.Back, r.Range(-0.05f, 0.05f)), V(0, 0.14f, 0));
				k.Paint(new(0.12f, 1f, 0.68f), 0.25f, 0.1f, 2.6f, 4).Box(V(0, 0, 0), V(0.72f, 1.5f, 0.6f), 0.02f).Box(V(0, 1.5f, 0), V(0.6f, 0.5f, 0.5f), 0.2f); k.At = Transform3D.Identity;
				break;
			case GearKind.Desk:
				k.Paint(Mid, 0.5f).Box(V(-0.88f, 0, 0), V(0.08f, 0.7f, 0.8f)).Box(V(0.7f, 0, 0), V(0.42f, 0.7f, 0.8f)); k.Paint(Wood, 0.6f).Box(V(0, 0.7f, 0), V(1.94f, 0.07f, 0.9f));
				foreach (var x in (float[])[-0.45f, 0.3f]) { k.Paint(Dark, 0.4f).Box(V(x, 0.77f, -0.15f), V(0.22f, 0.12f, 0.2f)).Box(V(x, 0.86f, -0.18f), V(0.64f, 0.44f, 0.08f)); k.Paint(r.Pick([Cyan, Acid, Amber]), 0.3f, 0, 2.2f, 1).Box(V(x, 0.9f, -0.13f), V(0.56f, 0.36f, 0.02f)); }
				k.Paint(Dark, 0.6f).Box(V(-0.42f, 0.77f, 0.22f), V(0.5f, 0.03f, 0.18f)); k.Paint(White, 0.8f).Box(V(0.3f, 0.77f, 0.2f), V(0.24f, 0.02f, 0.3f)); k.Paint(Red, 0.4f).Tube(V(0.72f, 0.77f, 0.2f), 0.06f, 0.06f, 0.12f, 6);
				break;
			case GearKind.Gurney:
				k.Paint(Steel, 0.3f, 0.8f); foreach (var x in (float[])[-0.8f, 0.8f]) foreach (var z in (float[])[-0.3f, 0.3f]) k.Box(V(x, 0, z), V(0.06f, 0.6f, 0.06f));
				k.Box(V(0, 0.58f, 0), V(1.9f, 0.06f, 0.8f)); k.Paint(new(0.45f, 0.62f, 0.62f), 0.7f).Box(V(0, 0.64f, 0), V(1.8f, 0.12f, 0.7f), 0.03f); k.Paint(White, 0.8f).Box(V(-0.72f, 0.76f, 0), V(0.3f, 0.08f, 0.5f), 0.03f);
				k.Paint(new(0.35f, 0.02f, 0.03f), 0.15f).Box(V(0.1f, 0.761f, 0.05f), V(0.6f, 0.005f, 0.4f)).Box(V(-0.3f, 0.761f, -0.1f), V(0.3f, 0.005f, 0.24f)); k.Paint(Dark, 0.6f).Box(V(0.45f, 0.76f, 0), V(0.08f, 0.02f, 0.74f)).Box(V(-0.35f, 0.76f, 0), V(0.08f, 0.02f, 0.74f));
				break;
			case GearKind.Crate:
				var c = r.Pick([Wood, Mid, Teal]); k.Paint(c, 0.7f).Box(V(0, 0, 0), V(0.84f, 0.74f, 0.84f), 0.03f); k.Paint(c * 0.6f, 0.6f); foreach (var x in (float[])[-0.36f, 0.36f]) k.Box(V(x, 0, 0.42f), V(0.1f, 0.74f, 0.04f)).Box(V(x, 0.74f, 0), V(0.1f, 0.025f, 0.84f)); k.Paint(Yellow, 0.6f).Box(V(0, 0.26f, 0.42f), V(0.3f, 0.22f, 0.02f));
				if (r.Chance(0.5f)) { k.At = new Transform3D(new Basis(Vector3.Up, 0.4f), V(0.05f, 0.75f, 0)); k.Paint(Mid, 0.7f).Box(V(0, 0, 0), V(0.55f, 0.45f, 0.5f), 0.03f); k.At = Transform3D.Identity; }
				break;
			case GearKind.Barrel:
				k.Paint(Yellow, 0.45f, 0.2f).Tube(V(0, 0, 0), 0.36f, 0.36f, 0.95f, 12); k.Paint(Dark, 0.4f, 0.5f).Tube(V(0, 0.3f, 0), 0.38f, 0.38f, 0.05f, 12).Tube(V(0, 0.62f, 0), 0.38f, 0.38f, 0.05f, 12).Box(V(0, 0.38f, 0.35f), V(0.24f, 0.2f, 0.04f)); k.Paint(Acid, 0.2f, 0, 1.8f, 3).Tube(V(0.1f, 0.95f, 0.08f), 0.09f, 0.09f, 0.02f, 8);
				break;
			case GearKind.Shelf:
				k.Paint(Steel, 0.4f, 0.7f); foreach (var x in (float[])[-0.94f, 0.94f]) k.Box(V(x, 0, 0), V(0.06f, 1.7f, 0.7f)); for (var i = 0; i < 4; i++) k.Paint(Steel, 0.4f, 0.7f).Box(V(0, 0.1f + i * 0.5f, 0), V(1.9f, 0.04f, 0.72f));
				for (var i = 0; i < 4; i++) for (var x = -0.8f; x < 0.8f; x += r.Range(0.16f, 0.32f)) { var glow = r.Chance(0.2f); k.Paint(r.Pick([White, Wood, Teal, Red, Mid, Yellow]), 0.5f, 0, glow ? 1.4f : 0, 3).Box(V(x, 0.14f + i * 0.5f, r.Range(-0.1f, 0.16f)), V(r.Range(0.1f, 0.22f), r.Range(0.12f, 0.36f), 0.24f)); }
				break;
			case GearKind.GunRack:
				k.Paint(Dark, 0.5f, 0.4f).Box(V(0, 0, -0.2f), V(1.92f, 1.8f, 0.4f), 0.03f); k.Paint(Mid, 0.4f, 0.6f).Box(V(0, 0.1f, 0.1f), V(1.9f, 0.3f, 0.4f)); k.Paint(Red, 0.4f, 0, 1.6f, 3).Box(V(0, 1.68f, 0.01f), V(1.7f, 0.05f, 0.02f));
				for (var i = 0; i < 6; i++) if (r.Chance(0.8f)) { var x = -0.75f + i * 0.3f; k.Paint(Mid * 0.7f, 0.35f, 0.7f).Box(V(x, 0.4f, 0.05f), V(0.07f, 1.1f, 0.1f)).Box(V(x, 0.8f, 0.12f), V(0.05f, 0.2f, 0.12f)); k.Paint(Wood, 0.6f).Box(V(x, 0.4f, 0.06f), V(0.09f, 0.36f, 0.14f)); }
				break;
			case GearKind.Table:
				k.Paint(Steel, 0.3f, 0.8f).Box(V(0, 0, 0), V(0.12f, 0.72f, 0.12f)).Box(V(0, 0, 0), V(1.1f, 0.04f, 0.4f)); k.Paint(White * 0.9f, 0.4f).Box(V(0, 0.72f, 0), V(1.8f, 0.05f, 0.8f), 0.01f); foreach (var z in (float[])[-0.42f, 0.42f]) if (r.Chance(0.85f)) k.Paint(Teal, 0.5f).Tube(V(r.Range(-0.6f, 0.6f), 0, z), 0.16f, 0.16f, 0.45f, 8);
				for (var i = 0; i < 4; i++) if (r.Chance(0.7f)) { var x = -0.7f + i * 0.45f; k.Paint(r.Pick([White, Red, Mid]), 0.5f).Box(V(x, 0.77f, r.Range(-0.2f, 0.2f)), V(0.3f, 0.03f, 0.22f)); if (r.Chance(0.5f)) k.Paint(White, 0.3f).Tube(V(x + 0.05f, 0.8f, 0), 0.05f, 0.06f, 0.11f, 7); }
				break;
			case GearKind.Planter: // the light above them still works, which explains a lot
				k.Paint(Mid, 0.5f, 0.3f).Box(V(0, 0, 0), V(2.9f, 0.5f, 0.9f), 0.03f); k.Paint(new(0.05f, 0.035f, 0.025f, 0.2f), 0.9f).Box(V(0, 0.5f, 0), V(2.7f, 0.03f, 0.7f)); foreach (var x in (float[])[-1.4f, 1.4f]) k.Paint(Steel, 0.3f, 0.8f).Box(V(x, 0.5f, 0), V(0.05f, 1.1f, 0.05f)); k.Paint(Steel, 0.3f, 0.8f).Box(V(0, 1.58f, 0), V(2.86f, 0.07f, 0.24f)); k.Paint(new(0.75f, 0.3f, 1f), 0.4f, 0, 1.8f).Box(V(0, 1.565f, 0), V(2.6f, 0.02f, 0.14f));
				for (var i = 0; i < 26; i++) { float x = r.Range(-1.25f, 1.25f), z = r.Range(-0.28f, 0.28f), h = r.Range(0.15f, 0.7f); var sick = r.Chance(0.3f); k.At = new Transform3D(new Basis(Vector3.Up, r.Range(0, 6)) * new Basis(Vector3.Right, r.Range(-0.4f, 0.4f)), V(x, 0.5f, z)); k.Paint(sick ? new(0.2f, 0.1f, 0.3f) : new(0.06f, r.Range(0.16f, 0.34f), 0.07f), 0.6f).Box(V(0, 0, 0), V(0.03f, h, 0.03f)).Box(V(0, h * 0.6f, 0), V(0.2f, 0.02f, 0.09f)).Box(V(0, h, 0), V(0.09f, 0.03f, 0.22f)); if (sick) k.Paint(Acid, 0.2f, 0, 1.8f, 3).Box(V(0, h, 0), V(0.07f, 0.07f, 0.07f)); } k.At = Transform3D.Identity;
				break;
			case GearKind.Container:
				var paint = r.Pick([Teal, Red * 0.8f, Mid, Yellow * 0.7f]); k.Paint(paint with { A = 1 }, 0.55f).Box(V(0, 0.08f, 0), V(3.86f, 2.2f, 1.86f), 0.03f); for (var x = -1.75f; x < 1.8f; x += 0.35f) foreach (var z in (float[])[-0.93f, 0.93f]) k.Box(V(x, 0.2f, z), V(0.16f, 1.95f, 0.07f)); k.Paint(Dark, 0.5f); foreach (var x in (float[])[-1.9f, 1.9f]) foreach (var z in (float[])[-0.9f, 0.9f]) k.Box(V(x, 0, z), V(0.16f, 2.32f, 0.16f));
				k.Paint(Steel, 0.3f, 0.8f); foreach (var z in (float[])[-0.4f, -0.12f, 0.12f, 0.4f]) k.Box(V(1.95f, 0.2f, z), V(0.05f, 1.95f, 0.05f)); k.Paint(White, 0.6f).Box(V(1.2f, 1.5f, 0.97f), V(0.7f, 0.4f, 0.02f));
				break;
			case GearKind.Core: // it was switched off years ago
				k.Paint(Mid, 0.35f, 0.7f).Tube(V(0, 0, 0), 1.95f, 1.8f, 0.5f, 18).Tube(V(0, 3.1f, 0), 1.35f, 1.1f, 0.5f, 18); k.Paint(Yellow, 0.5f).Tube(V(0, 0.5f, 0), 1.6f, 1.6f, 0.06f, 18); k.Paint(new(0.1f, 0.9f, 0.6f), 0.2f, 0, 1.5f, 3).Tube(V(0, 0.55f, 0), 0.75f, 0.75f, 2.55f, 14);
				for (var i = 0; i < 8; i++) { var a = i * Mathf.Tau / 8; k.Paint(Steel, 0.3f, 0.8f).Box(V(Mathf.Cos(a) * 1.15f, 0.5f, Mathf.Sin(a) * 1.15f), V(0.2f, 2.65f, 0.2f)); } for (var i = 0; i < 4; i++) k.Paint(Dark, 0.5f).Tube(V(0, 0.9f + i * 0.6f, 0), 1.26f, 1.26f, 0.1f, 18, false);
				break;
			case GearKind.Locker:
				k.Paint(new(0.3f, 0.42f, 0.44f), 0.45f).Box(V(0, 0, -0.1f), V(0.94f, 1.9f, 0.6f), 0.02f); foreach (var x in (float[])[-0.23f, 0.23f]) { k.Paint(new(0.36f, 0.48f, 0.5f), 0.4f).Box(V(x, 0.08f, 0.2f), V(0.42f, 1.74f, 0.04f)); k.Paint(Dark, 0.6f); for (var i = 0; i < 4; i++) k.Box(V(x, 1.5f + i * 0.06f, 0.225f), V(0.24f, 0.025f, 0.01f)); k.Paint(Steel, 0.2f, 0.9f).Box(V(x + 0.14f, 0.9f, 0.23f), V(0.03f, 0.14f, 0.03f)); }
				break;
			case GearKind.LabCart:
				k.Paint(Steel, 0.25f, 0.8f); foreach (var x in (float[])[-0.34f, 0.34f]) foreach (var z in (float[])[-0.27f, 0.27f]) k.Box(V(x, 0.08f, z), V(0.05f, 0.8f, 0.05f)); k.Box(V(0, 0.3f, 0), V(0.76f, 0.04f, 0.62f)).Box(V(0, 0.8f, 0), V(0.8f, 0.05f, 0.66f));
				k.Paint(Dark, 0.6f); foreach (var x in (float[])[-0.34f, 0.34f]) foreach (var z in (float[])[-0.27f, 0.27f]) k.Box(V(x, 0, z), V(0.05f, 0.1f, 0.1f)); k.Paint(Teal, 0.5f).Box(V(-0.1f, 0.34f, 0), V(0.4f, 0.24f, 0.4f), 0.02f); k.Paint(White, 0.5f).Box(V(0.22f, 0.34f, 0.05f), V(0.16f, 0.16f, 0.3f)); k.Paint(Acid, 0.2f, 0, 1.6f, 3).Tube(V(-0.26f, 0.85f, 0.2f), 0.05f, 0.05f, 0.14f, 6);
				break;
		}
	}

	private static void Counter(MeshKit k, float w, float d)
	{
		k.Paint(Dark, 0.5f).Box(V(0, 0, 0), V(w - 0.1f, 0.1f, d - 0.16f)); k.Paint(White, 0.45f).Box(V(0, 0.1f, 0), V(w, 0.68f, d - 0.08f)); k.Paint(Mid, 0.22f, 0.1f).Box(V(0, 0.78f, 0), V(w, 0.08f, d));
		for (var x = -w / 2 + 0.25f; x < w / 2; x += 0.49f) { k.Paint(Teal, 0.45f).Box(V(x, 0.16f, d / 2 - 0.05f), V(0.42f, 0.56f, 0.03f)); k.Paint(Steel, 0.2f, 0.9f).Box(V(x, 0.62f, d / 2 - 0.02f), V(0.2f, 0.03f, 0.03f)); }
	}

	private static void Glassware(MeshKit k, MeshKit glass, Rng r, float half, float y)
	{
		for (var x = -half + 0.1f; x < half - 0.1f; x += r.Range(0.2f, 0.42f))
		{
			var z = r.Range(-0.22f, 0.2f); var c = r.Pick([Acid, Cyan, Amber, new Color(1f, 0.3f, 0.55f)]);
			switch (r.Int(0, 6))
			{
				case 0 or 1: k.Paint(c, 0.1f, 0, 1.5f, 3).Tube(V(x, y, z), 0.09f, 0.06f, 0.1f, 8); glass.Paint(Colors.White).Tube(V(x, y, z), 0.11f, 0.035f, 0.24f, 8, false); break;
				case 2: k.Paint(Wood, 0.6f).Box(V(x, y, z), V(0.3f, 0.05f, 0.1f)); for (var i = 0; i < 4; i++) k.Paint(c, 0.1f, 0, 1.3f, 3).Tube(V(x - 0.11f + i * 0.075f, y + 0.04f, z), 0.025f, 0.025f, r.Range(0.08f, 0.17f), 5); break;
				case 3: // a microscope
					k.Paint(Dark, 0.35f).Box(V(x, y, z), V(0.2f, 0.05f, 0.28f)).Box(V(x, y, z - 0.09f), V(0.08f, 0.36f, 0.08f)); k.Paint(White, 0.35f).Box(V(x, y + 0.3f, z), V(0.1f, 0.1f, 0.26f)); k.Paint(Steel, 0.2f, 0.9f).Tube(V(x, y + 0.36f, z - 0.06f), 0.04f, 0.04f, 0.14f, 6).Tube(V(x, y + 0.16f, z + 0.06f), 0.03f, 0.04f, 0.14f, 6); k.Paint(Cyan, 0.2f, 0, 2.5f).Box(V(x, y + 0.05f, z + 0.06f), V(0.08f, 0.02f, 0.08f)); break;
				case 4: k.Paint(Dark, 0.4f).Box(V(x, y, z - 0.1f), V(0.4f, 0.34f, 0.08f)); k.Paint(c, 0.3f, 0, 2f, 1).Box(V(x, y + 0.04f, z - 0.05f), V(0.34f, 0.26f, 0.02f)); x += 0.14f; break;
				case 5: k.Paint(White, 0.85f).Box(V(x, y, z), V(0.22f, 0.03f, 0.3f)); break;
				default: k.Paint(Steel, 0.2f, 0.9f).Box(V(x, y, z), V(0.24f, 0.06f, 0.18f)); break;
			}
		}
	}
}
