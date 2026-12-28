using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>A picture of the whole floor, eight points per metre: red is plague, green is ichor, blue is burnt, alpha is blood. The floor shader reads it, so the fight stays visible.</summary>
public sealed class Stains
{
	private const int PerMetre = 8;
	private readonly int _w, _h; private readonly byte[] _data; private readonly Image _image; private bool _dirty; private float _wait;
	public readonly ImageTexture Texture;

	public Stains(Lab lab, Rng rng)
	{
		_w = lab.Width * PerMetre; _h = lab.Height * PerMetre; _data = new byte[_w * _h * 4];
		foreach (var r in lab.Rooms)
		{
			var m = new Vector2(r.Middle.X + 0.5f, r.Middle.Y + 0.5f);
			if (r.Kind == RoomKind.PatientZero) { for (var i = 0; i < 26; i++) Add(new(rng.Range(r.X, r.X + r.W), rng.Range(r.Y, r.Y + r.H)), rng.Range(1.2f, 3.4f), 0, 0.8f); }
			if (r.HasNest) { Add(m, 4.6f, 0, 1); for (var i = 0; i < 9; i++) Add(new(rng.Range(r.X, r.X + r.W), rng.Range(r.Y, r.Y + r.H)), rng.Range(0.8f, 2f), 0, 0.8f); }
			else if (r.Kind != RoomKind.Airlock) for (var i = rng.Int(1, 3); i > 0; i--) Add(new(rng.Range(r.X, r.X + r.W), rng.Chance(0.5f) ? r.Y : r.Y + r.H), rng.Range(0.8f, 2.2f), 0, 0.9f);
		}
		foreach (var g in lab.Gear.Where(g => g.Alive && rng.Chance(0.5f))) Add(new(g.At.X + 0.5f, g.At.Y + 0.5f), rng.Range(0.6f, 1.2f), 0, 0.7f); // a hint for people who look
		_image = Image.CreateFromData(_w, _h, false, Image.Format.Rgba8, _data); Texture = ImageTexture.CreateFromImage(_image);
	}

	/// <summary>channel 0 plague, 1 ichor, 2 burnt, 3 blood; a negative amount cleans</summary>
	public void Add(Vector2 at, float radius, int channel, float amount)
	{
		int x0 = Math.Max(0, (int)((at.X - radius) * PerMetre)), x1 = Math.Min(_w - 1, (int)((at.X + radius) * PerMetre)), y0 = Math.Max(0, (int)((at.Y - radius) * PerMetre)), y1 = Math.Min(_h - 1, (int)((at.Y + radius) * PerMetre));
		for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++)
			{
				var d = new Vector2((x + 0.5f) / PerMetre, (y + 0.5f) / PerMetre).DistanceTo(at) / radius; if (d >= 1) continue;
				var i = (y * _w + x) * 4 + channel; _data[i] = (byte)Math.Clamp(_data[i] + amount * 255 * (1 - d * d), 0, 255);
			}
		_dirty = true;
	}

	/// <summary>0..1 at a place</summary>
	public float Get(Vector2 at, int channel) { int x = (int)(at.X * PerMetre), y = (int)(at.Y * PerMetre); return x < 0 || y < 0 || x >= _w || y >= _h ? 0 : _data[(y * _w + x) * 4 + channel] / 255f; }

	public void Update(float dt)
	{
		if ((_wait -= dt) > 0 || !_dirty) return; _dirty = false; _wait = 0.06f;
		_image.SetData(_w, _h, false, Image.Format.Rgba8, _data); Texture.Update(_image);
	}
}
