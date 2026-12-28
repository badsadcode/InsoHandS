using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>
/// What an old building collects: pipes, cable trays, ducts, ribs, panels, signs over the doors, and rubbish on the floor. Nobody can bump into any of it.
/// Everything follows stretches of straight wall (<see cref="Run"/>), so it works for any laboratory the generator thinks of.
/// `Walls` is for first person only, because it hangs where the view from above has cut the walls away; `Litter` is for both.
/// </summary>
public sealed class Fittings
{
	/// <summary>a straight wall of `Long` tiles, seen from the side where one can stand; `In` points away from it</summary>
	private readonly record struct Run(Cell From, Cell Along, Cell In, int Long, float Floor, float Ceil, Room? Room)
	{
		public Vector3 At(float t, float y, float off) { float x = From.X + (In.X < 0 ? 1 : 0), z = From.Y + (In.Y < 0 ? 1 : 0); return new(x + Along.X * t + In.X * off, y, z + Along.Y * t + In.Y * off); }
	}
	private const int Chunk = 24; private readonly Lab _lab; private readonly Rng _rng; private readonly Dictionary<(int, int), MeshKit> _walls = [], _litter = []; private MeshKit _k = null!;
	private static readonly Color Steel = new(0.24f, 0.265f, 0.28f), Dark = new(0.09f, 0.1f, 0.12f, 0.5f), Rust = new(0.36f, 0.17f, 0.09f), Red = new(0.5f, 0.07f, 0.05f), Teal = new(0.12f, 0.36f, 0.36f), Yellow = new(0.72f, 0.5f, 0.08f), Pale = new(0.55f, 0.6f, 0.58f);

	public static void Build(Lab lab, Rng rng, Node3D inside, Node3D both)
	{
		var f = new Fittings(lab, rng); foreach (var r in f.Runs()) f.Dress(r); f.Beams(); f.Ducts(); f.Signs(); f.Rubbish();
		foreach (var (set, to, shadow) in ((Dictionary<(int, int), MeshKit>, Node3D, bool)[])[(f._walls, inside, true), (f._litter, both, false)]) foreach (var k in set.Values) if (!k.Empty) to.AddChild(new MeshInstance3D { Mesh = k.Mesh(LabKit.Material), CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });
	}
	private Fittings(Lab lab, Rng rng) { _lab = lab; _rng = rng; }
	private MeshKit In(Dictionary<(int, int), MeshKit> set, Vector3 at) { var key = ((int)at.X / Chunk, (int)at.Z / Chunk); if (!set.TryGetValue(key, out var k)) set[key] = k = new MeshKit(); k.At = Transform3D.Identity; return _k = k; }

	private bool Plain(Cell c) => _lab[c] == Tile.Floor && _lab.RampAt(c) == null && _lab.LadderAt(c) == null && _lab.LiftAt(c) == null;
	private IEnumerable<Run> Runs()
	{
		foreach (var side in Cell.Sides)
		{
			var along = side.X != 0 ? new Cell(0, 1) : new Cell(1, 0); bool Same(Cell a, Cell b) => _lab.Floor(a) == _lab.Floor(b) && _lab.Ceil(a) == _lab.Ceil(b) && _lab.RoomAt(a) == _lab.RoomAt(b); bool Ok(Cell c) => Plain(c) && _lab[c + side] == Tile.Wall;
			for (var y = 0; y < _lab.Height; y++) for (var x = 0; x < _lab.Width; x++)
				{ var c = new Cell(x, y); if (!Ok(c) || Ok(c + along * -1) && Same(c, c + along * -1)) continue; var n = 1; while (Ok(c + along * n) && Same(c, c + along * n)) n++; yield return new(c, along, side * -1, n, _lab.Floor(c), _lab.Ceil(c), _lab.RoomAt(c)); }
		}
	}

	/// <summary>a box on a wall: from t0 to t1 along it, y0 to y1 up, o0 to o1 away from it</summary>
	private void Bar(Run r, float t0, float t1, float y0, float y1, float o0, float o1, float bevel = 0) { Vector3 a = r.At(t0, y0, o0), b = r.At(t1, y0, o1); _k.Box(new((a.X + b.X) / 2, y0, (a.Z + b.Z) / 2), new(Mathf.Abs(a.X - b.X), y1 - y0, Mathf.Abs(a.Z - b.Z)), bevel); }
	private void Pipe(Vector3 a, Vector3 b, float r, int sides = 7) { var up = (b - a).Normalized(); var x = Mathf.Abs(up.Y) > 0.9f ? Vector3.Right : Vector3.Up; _k.At = new Transform3D(new Basis(x, up, x.Cross(up)), a); _k.Tube(Vector3.Zero, r, r, a.DistanceTo(b), sides, false); _k.At = Transform3D.Identity; }
	private void Disc(Vector3 at, Cell normal, float r, float deep) { var up = new Vector3(normal.X, 0, normal.Y); _k.At = new Transform3D(new Basis(Vector3.Up, up, Vector3.Up.Cross(up)), at); _k.Tube(Vector3.Zero, r, r, deep, 10); _k.At = Transform3D.Identity; }

	private void Dress(Run r)
	{
		In(_walls, r.At(r.Long / 2f, 0, 0)); var hall = r.Room is { Hall: true }; var tall = r.Ceil - r.Floor; if (tall < 2.6f) return; float start = r.Along.X != 0 ? r.From.X : r.From.Y;
		// a foot along the wall, and a strip that wheels have rubbed bare
		_k.Paint(Steel * 0.55f, 0.55f, 0.6f); Bar(r, 0, r.Long, r.Floor, r.Floor + 0.14f, 0, 0.05f); if (r.Room == null) { _k.Paint(Steel * 0.8f, 0.35f, 0.8f); Bar(r, 0, r.Long, r.Floor + 0.62f, r.Floor + 0.74f, 0, 0.04f); }
		// ribs, on the same lines on both sides of a corridor
		var step = hall ? 6 : 4; for (var t = (step - start % step) % step; t <= r.Long; t += step) { if (t < 0.4f || t > r.Long - 0.4f) continue; var w = hall ? 0.24f : 0.15f; _k.Paint(Steel * 0.7f, 0.5f, 0.6f); Bar(r, t - w, t + w, r.Floor, r.Ceil, 0, hall ? 0.26f : 0.16f); _k.Paint(Steel, 0.3f, 0.8f); foreach (var y in (float[])[0.3f, 1.2f, tall - 0.5f]) foreach (var s in (float[])[-0.6f, 0.6f]) Bar(r, t + s * w - 0.025f, t + s * w + 0.025f, r.Floor + y, r.Floor + y + 0.05f, 0, (hall ? 0.26f : 0.16f) + 0.02f); }
		if (r.Long < 3) return; var u = _rng.Unit(); var top = Mathf.Min(r.Ceil - 0.28f, r.Floor + 3.9f);
		if (u < (r.Room == null ? 0.6f : 0.42f)) // pipes
		{
			var n = _rng.Int(2, hall ? 4 : 3); var y = top; float o = 0; for (var i = 0; i < n; i++)
			{
				var rad = _rng.Pick([0.06f, 0.08f, 0.11f, 0.14f]); y -= rad; o = 0.2f + rad * 0.5f; var rusty = _rng.Chance(0.35f); _k.Paint(rusty ? Rust : _rng.Pick([Steel * 0.9f, Red, Teal, Pale * 0.8f, Yellow * 0.8f]), rusty ? 0.75f : 0.35f, rusty ? 0.2f : _rng.Chance(0.5f) ? 0.7f : 0.1f); Pipe(r.At(0, y, o), r.At(r.Long, y, o), rad);
				_k.Paint(Steel * 0.7f, 0.4f, 0.8f); for (var t = _rng.Range(0.8f, 2); t < r.Long; t += _rng.Range(2, 3.2f)) Pipe(r.At(t - 0.05f, y, o), r.At(t + 0.05f, y, o), rad + 0.03f);
				if (_rng.Chance(0.4f)) { var t = _rng.Range(0.6f, r.Long - 0.6f); if (Free(r, t)) { _k.Paint(Steel * 0.8f, 0.4f, 0.7f); Pipe(r.At(t, r.Floor, 0.13f), r.At(t, y, 0.13f), 0.05f); Pipe(r.At(t, y, 0.13f), r.At(t, y, o), 0.05f); _k.Paint(Red, 0.4f); Disc(r.At(t, r.Floor + 1.15f, 0.18f), r.In, 0.13f, 0.03f); } } // down to a valve
				y -= rad + 0.06f;
			}
			_k.Paint(Steel * 0.6f, 0.5f, 0.7f); for (var t = 1f; t < r.Long; t += 3) Bar(r, t - 0.03f, t + 0.03f, y, top + 0.05f, 0, 0.12f);
		}
		else if (u < 0.85f) // cables
		{
			var y = top - 0.15f; _k.Paint(Steel * 0.75f, 0.45f, 0.7f); Bar(r, 0, r.Long, y, y + 0.03f, 0.03f, 0.42f); Bar(r, 0, r.Long, y, y + 0.12f, 0.4f, 0.43f); for (var t = 0.7f; t < r.Long; t += 2) Bar(r, t - 0.03f, t + 0.03f, y - 0.22f, y, 0, 0.36f);
			for (var i = 0; i < 4; i++) { _k.Paint(_rng.Pick([Dark, Dark, new Color(0.3f, 0.05f, 0.04f, 0.5f), new Color(0.05f, 0.12f, 0.25f, 0.5f)]), 0.6f); Pipe(r.At(0, y + 0.07f, 0.09f + i * 0.08f), r.At(r.Long, y + 0.07f, 0.09f + i * 0.08f), 0.032f, 5); }
			for (var i = _rng.Int(0, r.Long / 4); i > 0; i--) { var t = _rng.Range(0.3f, r.Long - 1.2f); _k.Paint(Dark, 0.6f); var p = r.At(t, y, 0.45f); for (var j = 1; j <= 5; j++) { var q = r.At(t + j * 0.18f, y - Mathf.Sin(j / 5f * Mathf.Pi) * 0.5f, 0.45f); Pipe(p, q, 0.025f, 4); p = q; } } // one that has come loose
		}
		for (var t = _rng.Range(0.9f, 2.5f); t < r.Long - 0.8f; t += _rng.Range(2.4f, hall ? 6 : 5)) if (Free(r, t) && (t + start) % step is > 0.75f and var m && m < step - 0.75f) Panel(r, t, top - 0.9f);
	}
	private bool Free(Run r, float t) { foreach (var d in (float[])[-0.5f, 0.5f]) if (!_lab.Walkable(r.From + r.Along * Mathf.Clamp((int)(t + d), 0, r.Long - 1))) return false; return true; }

	private void Panel(Run r, float t, float under)
	{
		var y = r.Floor; switch (_rng.Int(0, 6))
		{
			case 0: // fuses, with a pipe for the cables
				_k.Paint(Pale * 0.75f, 0.45f); Bar(r, t - 0.32f, t + 0.32f, y + 1.05f, y + 1.85f, 0, 0.17f, 0.02f); _k.Paint(Dark, 0.5f); Bar(r, t - 0.25f, t + 0.25f, y + 1.45f, y + 1.76f, 0.16f, 0.18f); _k.Paint(new(1f, 0.45f, 0.1f), 0.3f, 0, 1.6f, 2); for (var i = 0; i < 4; i++) Bar(r, t - 0.2f + i * 0.12f, t - 0.15f + i * 0.12f, y + 1.62f, y + 1.67f, 0.17f, 0.19f); _k.Paint(Steel, 0.4f, 0.7f); Pipe(r.At(t, y + 1.8f, 0.08f), r.At(t, under + 0.7f, 0.08f), 0.03f, 6); break;
			case 1: // a screen nobody switched off
				_k.Paint(Dark, 0.4f); Bar(r, t - 0.44f, t + 0.44f, y + 1.25f, y + 1.85f, 0, 0.1f); var shade = _rng.Pick([new Color(0.3f, 1f, 0.7f), new Color(0.3f, 0.6f, 0.95f)]); _k.Paint(shade, 0.2f, 0, 0.7f, 1); Vector3 a = r.At(t - 0.38f, y + 1.31f, 0.105f), b = r.At(t + 0.38f, y + 1.31f, 0.105f); if (new Vector3(r.In.X, 0, r.In.Y).Dot((b - a).Cross(Vector3.Up)) < 0) (a, b) = (b, a); _k.Quad(a, b, b + Vector3.Up * 0.48f, a + Vector3.Up * 0.48f, new(r.In.X, 0, r.In.Y)); break;
			case 2: // it would have helped
				_k.Paint(Red * 0.6f, 0.5f); Bar(r, t - 0.2f, t + 0.2f, y + 0.85f, y + 1.5f, 0, 0.03f); if (_rng.Chance(0.75f)) { _k.Paint(Red, 0.3f, 0.1f); Pipe(r.At(t, y + 0.9f, 0.12f), r.At(t, y + 1.32f, 0.12f), 0.085f, 8); _k.Paint(Dark, 0.5f); Pipe(r.At(t, y + 1.32f, 0.12f), r.At(t, y + 1.42f, 0.12f), 0.03f, 6); } break;
			case 3: // a cover that is screwed on, or was
				_k.Paint(Steel * 0.85f, 0.38f, 0.75f); Bar(r, t - 0.6f, t + 0.6f, y + 0.95f, y + 2.05f, 0, 0.05f, 0.015f); _k.Paint(Steel * 0.4f, 0.5f, 0.6f); for (var i = 0; i < 5; i++) Bar(r, t - 0.42f, t + 0.42f, y + 1.15f + i * 0.09f, y + 1.19f + i * 0.09f, 0.045f, 0.075f); _k.Paint(Yellow, 0.5f); Bar(r, t - 0.55f, t + 0.55f, y + 1.88f, y + 1.95f, 0.04f, 0.055f); break;
			case 4: // open, with its insides out
				_k.Paint(Dark * 0.6f, 0.8f); Bar(r, t - 0.4f, t + 0.4f, y + 0.9f, y + 1.7f, 0, 0.02f); _k.Paint(Steel, 0.4f, 0.8f); Bar(r, t - 0.46f, t - 0.4f, y + 0.85f, y + 1.75f, 0, 0.07f); Bar(r, t + 0.4f, t + 0.46f, y + 0.85f, y + 1.75f, 0, 0.07f); Bar(r, t - 0.46f, t + 0.46f, y + 1.7f, y + 1.76f, 0, 0.07f); for (var i = 0; i < 6; i++) { _k.Paint(_rng.Pick([Red, Teal, Yellow, Dark]), 0.6f); var x = _rng.Range(-0.3f, 0.3f); Pipe(r.At(t + x, y + 1.66f, 0.03f), r.At(t + x * 0.6f, y + _rng.Range(0.5f, 1.3f), _rng.Range(0.05f, 0.2f)), 0.018f, 4); } _k.Paint(new(0.5f, 0.75f, 1f), 0.2f, 0, 2.5f, 2); Bar(r, t - 0.03f, t + 0.03f, y + 1.2f, y + 1.25f, 0.02f, 0.05f); break;
			case 5: // gauges
				_k.Paint(Steel * 0.6f, 0.5f, 0.6f); Bar(r, t - 0.5f, t + 0.5f, y + 1.3f, y + 1.7f, 0, 0.05f); for (var i = 0; i < 3; i++) { var p = r.At(t - 0.32f + i * 0.32f, y + 1.5f, 0.05f); _k.Paint(Steel, 0.25f, 0.9f); Disc(p, r.In, 0.13f, 0.05f); _k.Paint(new Color(0.75f, 0.72f, 0.6f), 0.3f, 0, 0.12f); Disc(p, r.In, 0.1f, 0.056f); _k.Paint(Red, 0.4f); var d = _rng.Range(-0.05f, 0.05f); Bar(r, t - 0.33f + i * 0.32f + d, t - 0.31f + i * 0.32f + d, y + 1.49f, y + 1.57f, 0.1f, 0.112f); } break;
			default: // a notice board that nobody reads
				_k.Paint(new(0.3f, 0.19f, 0.1f, 0.75f), 0.8f); Bar(r, t - 0.55f, t + 0.55f, y + 1.1f, y + 1.8f, 0, 0.03f); for (var i = 0; i < 6; i++) { _k.Paint(_rng.Pick([Pale * 1.3f, Pale, new Color(0.7f, 0.62f, 0.35f)]) with { A = 1 }, 0.9f); float x = _rng.Range(-0.45f, 0.35f), z = _rng.Range(0.05f, 0.42f); Bar(r, t + x, t + x + 0.15f, y + 1.1f + z, y + 1.32f + z, 0.03f, 0.036f + i * 0.002f); } break;
		}
	}

	/// <summary>across the ceiling: beams in corridors, trusses in halls, both where the ribs are</summary>
	private void Beams()
	{
		foreach (var along in (Cell[])[new(1, 0), new(0, 1)]) // the way the beam goes
			for (var y = 1; y < _lab.Height - 1; y++) for (var x = 1; x < _lab.Width - 1; x++)
				{
					var c = new Cell(x, y); if (!Plain(c)) continue; var room = _lab.RoomAt(c); var line = along.X != 0 ? y : x; if (room != null && (!room.Hall || room.W >= room.H == (along.X != 0)) || line % (room == null ? 4 : 6) != 0) continue; var ceil = _lab.Ceil(c); var beside = along.X != 0 ? new Cell(0, -1) : new Cell(-1, 0); // the line runs between this tile and the one beside it
					bool Ok(Cell n) => _lab.Open(n) && _lab.Open(n + beside) && _lab.Ceil(n) == ceil && _lab.Ceil(n + beside) == ceil && _lab.RoomAt(n) == room; if (!Ok(c) || Ok(c + along * -1)) continue; var n = 1; while (Ok(c + along * n)) n++; if (room == null && (n > 8 || _lab.Open(c + along * -1) || _lab.Open(c + along * n)) || n < 3) continue;
					var deep = room == null ? 0.2f : 0.16f; Vector3 a = new(x, ceil - deep, y), b = a + new Vector3(along.X, 0, along.Y) * n; In(_walls, a); Vector3 Size(float wide, float high) => along.X != 0 ? new(n, high, wide) : new(wide, high, n); _k.Paint(Steel * 0.65f, 0.5f, 0.6f).Box((a + b) / 2, Size(0.3f, deep)); if (room == null) continue;
					var low = (a + b) / 2 + Vector3.Down * 0.55f; _k.Box(low, Size(0.2f, 0.1f)); for (var i = 0; i < n; i++) { var p = a + new Vector3(along.X, 0, along.Y) * i; var q = p + new Vector3(along.X, 0, along.Y); if (i % 2 == 0) Pipe(p + Vector3.Down * 0.5f, q, 0.04f, 4); else Pipe(p, q + Vector3.Down * 0.5f, 0.04f, 4); }
				}
	}

	/// <summary>one air duct the long way through a room, broken where the ceiling changes</summary>
	private void Ducts()
	{
		foreach (var r in _lab.Rooms)
		{
			var wide = r.W >= r.H; var at = (int)((wide ? r.H : r.W) * (_rng.Chance(0.5f) ? 0.3f : 0.7f)); var length = wide ? r.W : r.H; Cell C(int i) => wide ? new(r.X + i, r.Y + at) : new(r.X + at, r.Y + i); var high = r.Base + r.Tall - (r.Hall ? 1.55f : 0.72f); float w = r.Hall ? 0.85f : 0.6f, h = r.Hall ? 0.6f : 0.4f;
			for (var i = 0; i < length;)
			{
				if (!_lab.Open(C(i)) || high - _lab.Floor(C(i)) < 2.5f) { i++; continue; } var n = 1; while (i + n < length && _lab.Open(C(i + n)) && high - _lab.Floor(C(i + n)) >= 2.5f) n++;
				Vector3 P(float t) => wide ? new(r.X + t, high, r.Y + at + 0.5f) : new(r.X + at + 0.5f, high, r.Y + t); Vector3 S(float l, float y, float d) => wide ? new(l, y, d) : new(d, y, l); In(_walls, P(i + n / 2f)); _k.Paint(Steel * 0.95f, 0.42f, 0.75f).Box(P(i + n / 2f), S(n, h, w));
				for (var t = i + 1; t < i + n; t += 2) { _k.Paint(Steel * 0.6f, 0.4f, 0.8f).Box(P(t) + Vector3.Down * 0.03f, S(0.08f, h + 0.06f, w + 0.06f)); foreach (var s in (float[])[-0.45f, 0.45f]) Pipe(P(t) + (wide ? new Vector3(0, h, s * w) : new(s * w, h, 0)), P(t) + (wide ? new Vector3(0, r.Base + r.Tall - high, s * w) : new(s * w, r.Base + r.Tall - high, 0)), 0.015f, 4); if (t % 4 == 1) { _k.Paint(Dark, 0.7f).Box(P(t + 1) + Vector3.Down * 0.02f, S(0.7f, 0.03f, w * 0.7f)); _k.Paint(Steel * 0.7f, 0.4f, 0.7f); for (var j = 0; j < 4; j++) _k.Box(P(t + 0.74f + j * 0.17f) + Vector3.Down * 0.035f, S(0.05f, 0.03f, w * 0.7f)); } }
				i += n;
			}
		}
	}

	/// <summary>what is behind the door, for those who can still read: over each door, on the side of the corridor</summary>
	private void Signs()
	{
		var font = Hud.Font.GetImage();
		foreach (var d in _lab.Doors)
		{
			var room = _lab.Rooms[d.Room]; var text = Name(room.Kind); var front = d.Middle + d.Out; var y = _lab.Floor(d.Middle) + 2.36f; if (_lab.Ceil(front) - y < 0.32f) continue; Vector3 o = new(d.Out.X, 0, d.Out.Y), right = new(o.Z, 0, -o.X), mid = new Vector3(d.Middle.X + 0.5f, y, d.Middle.Y + 0.5f) + o * 0.51f; var px = Mathf.Min(0.034f, 2.7f / (text.Length * 6)); var w = text.Length * 6 * px; In(_walls, mid);
			Vector3 Size(float l, float h, float t) => d.Out.X != 0 ? new(t, h, l) : new(l, h, t); _k.Paint(Dark, 0.4f).Box(mid + o * 0.03f, Size(w + 0.16f, 0.32f, 0.06f)); var c = room.Kind == RoomKind.PatientZero ? new Color(1f, 0.18f, 0.12f) : new Color(0.45f, 1f, 0.8f); _k.Paint(c, 0.4f, 0, room.Kind == RoomKind.PatientZero ? 1.5f : 0.75f);
			for (var i = 0; i < text.Length; i++) for (var v = 0; v < 7; v++) for (var u = 0; u < 5; u++) if (text[i] != ' ' && font.GetPixel((text[i] - 32) * 6 + u, v).A > 0.5f) { var p = mid + o * 0.063f + right * ((i * 6 + u) * px - w / 2) + Vector3.Up * (0.045f + (6 - v) * 0.033f); _k.Quad(p, p + right * px, p + right * px + Vector3.Up * 0.033f, p + Vector3.Up * 0.033f, o); }
		}
	}
	public static string Name(RoomKind k) => k switch { RoomKind.BioLab => "BIOLOGY", RoomKind.ChemStore => "CHEMICAL STORAGE", RoomKind.LoadingBay => "LOADING BAY", RoomKind.PatientZero => "NO ENTRY", _ => k.ToString().ToUpperInvariant() };

	private void Rubbish()
	{
		for (var y = 0; y < _lab.Height; y++) for (var x = 0; x < _lab.Width; x++)
			{
				var c = new Cell(x, y); if (!Plain(c) || !_lab.Walkable(c)) continue; var wall = Cell.Sides.Any(s => _lab[c + s] == Tile.Wall); if (!_rng.Chance(wall ? 0.16f : 0.05f)) continue; var at = new Vector3(x + _rng.Range(0.2f, 0.8f), _lab.Floor(c), y + _rng.Range(0.2f, 0.8f)); var k = In(_litter, at); void Turn(Vector3 p) => k.At = new Transform3D(new Basis(Vector3.Up, _rng.Range(0, 6)), p);
				switch (_rng.Int(0, 5))
				{
					case 0 or 1: for (var i = _rng.Int(1, 5); i > 0; i--) { Turn(at + new Vector3(_rng.Range(-0.35f, 0.35f), 0.004f + i * 0.002f, _rng.Range(-0.35f, 0.35f))); k.Paint((Pale * _rng.Range(0.6f, 1.1f)) with { A = 1 }, 0.9f).Box(Vector3.Zero, new(0.21f, 0.004f, 0.29f)); } break; // reports
					case 2: for (var i = _rng.Int(3, 7); i > 0; i--) { Turn(at + new Vector3(_rng.Range(-0.4f, 0.4f), 0, _rng.Range(-0.4f, 0.4f))); var s = _rng.Range(0.04f, 0.14f); k.Paint((new Color(0.24f, 0.25f, 0.25f) * _rng.Range(0.7f, 1.2f)) with { A = 1 }, 0.95f).Box(Vector3.Zero, new(s, s * 0.7f, s * 1.3f)); } break; // what fell off the ceiling
					case 3: { var p = at + Vector3.Up * 0.02f; var a = _rng.Range(0, 6); k.Paint(Dark, 0.6f); for (var i = 0; i < 7; i++) { a += _rng.Range(-0.7f, 0.7f); var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.22f; if (!Plain(new(Mathf.FloorToInt(q.X), Mathf.FloorToInt(q.Z))) || _lab.Floor(new(Mathf.FloorToInt(q.X), Mathf.FloorToInt(q.Z))) != at.Y) break; Pipe(p, q, 0.02f, 4); p = q; } break; } // a cable
					case 4: Turn(at + Vector3.Up * 0.05f); k.At = k.At * new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), Vector3.Zero); k.Paint(_rng.Pick([Red, Teal, Pale]), 0.3f, 0.5f).Tube(Vector3.Zero, 0.045f, 0.045f, 0.13f, 7); break; // a can
					default: for (var i = _rng.Int(3, 6); i > 0; i--) { Turn(at + new Vector3(_rng.Range(-0.3f, 0.3f), 0, _rng.Range(-0.3f, 0.3f))); k.Paint(new(0.3f, 0.5f, 0.5f, 0.5f), 0.08f, 0.1f).Box(Vector3.Zero, new(_rng.Range(0.03f, 0.1f), 0.012f, 0.05f)); } break; // glass
				}
				k.At = Transform3D.Identity;
			}
	}
}
