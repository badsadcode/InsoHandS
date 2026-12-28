using Godot;
namespace InsoHandS;

/// <summary>
/// The drawn textures from assets/textures (list and rules: docs/UI_ASSETS.md). Surfaces of the building are packed into two pairs of texture arrays,
/// so that one material can draw all of it: `_a` holds colour and roughness, `_b` holds normal, metal and glow.
/// The delivered normal maps are nearly flat (at most 10 of 128 steps), so relief is made stronger here and gets more out of the drawing itself:
/// what is drawn dark lies deeper. Roughness is spread too, so that worn places shine and dirty ones do not.
/// </summary>
public static class Art
{
	public static readonly string[] Floors = ["floor_lab", "floor_small_tiles", "floor_steel", "floor_concrete", "floor_grate", "wall_top", "plague_flesh"], Walls = ["wall_lab", "wall_steel", "wall_corridor", "wall_strip_light", "wall_vent"];
	public static Texture2D Tex(string name) => GD.Load<Texture2D>($"res://assets/textures/{name}.png");
	private static Image? Read(string name) { var path = $"res://assets/textures/{name}.png"; if (!ResourceLoader.Exists(path)) return null; var i = GD.Load<Texture2D>(path).GetImage(); if (i.IsCompressed()) i.Decompress(); i.ClearMipmaps(); i.Convert(Image.Format.Rgba8); return i; }

	/// <summary>smaller pictures are repeated until they fill w by h</summary>
	public static (Texture2DArray A, Texture2DArray B) Pack(string[] names, int w, int h)
	{
		var a = new Godot.Collections.Array<Image>(); var b = new Godot.Collections.Array<Image>();
		foreach (var n in names)
		{
			var maps = ((string[])["color", "rough", "normal", "metal", "glow"]).Select(m => Read($"{n}_{m}")).ToArray(); int sw = maps[0]!.GetWidth(), sh = maps[0]!.GetHeight(); var d = maps.Select(m => m?.GetData()).ToArray(); byte[] pa = new byte[w * h * 4], pb = new byte[w * h * 4];
			float Lum(int x, int y) { var i = ((y + sh) % sh * sw + (x + sw) % sw) * 4; return (d[0]![i] * 0.3f + d[0]![i + 1] * 0.59f + d[0]![i + 2] * 0.11f) / 255; } var mean = 128f; if (d[1] is { } rough) { mean = 0; for (var i = 0; i < rough.Length; i += 4) mean += rough[i]; mean /= rough.Length / 4; }
			byte Tilt(byte drawn, float slope) => (byte)Mathf.Clamp(128 + (drawn - 128) * 4 + slope * 170, 20, 236); byte Shine(byte r) => (byte)Mathf.Clamp(mean * 0.8f + (r - mean) * 2, 26, 250);
			for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
				{
					int s = (y % sh * sw + x % sw) * 4, t = (y * w + x) * 4; for (var k = 0; k < 3; k++) pa[t + k] = d[0]![s + k]; pa[t + 3] = Shine(d[1]?[s] ?? 128);
					int px = x % sw, py = y % sh; pb[t] = Tilt(d[2]?[s] ?? 128, Lum(px - 1, py) - Lum(px + 1, py)); pb[t + 1] = Tilt(d[2]?[s + 1] ?? 128, Lum(px, py + 1) - Lum(px, py - 1)); pb[t + 2] = d[3]?[s] ?? 0; pb[t + 3] = d[4] == null ? (byte)0 : Math.Max(d[4]![s], Math.Max(d[4]![s + 1], d[4]![s + 2]));
				}
			foreach (var (list, p) in ((Godot.Collections.Array<Image>, byte[])[])[(a, pa), (b, pb)]) { var i = Image.CreateFromData(w, h, false, Image.Format.Rgba8, p); i.GenerateMipmaps(); list.Add(i); }
		}
		Texture2DArray ta = new(), tb = new(); ta.CreateFromImages(a); tb.CreateFromImages(b); return (ta, tb);
	}
}
