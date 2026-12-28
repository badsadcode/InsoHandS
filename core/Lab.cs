namespace InsoHandS.Core;

public enum Tile : byte { Void, Floor, Wall, Door }

public enum RoomKind { Airlock, BioLab, Servers, Containment, ChemStore, Surgery, Armoury, PatientZero, Atrium, Reactor, LoadingBay, Canteen, Hydroponics }

/// <summary>What stands in a laboratory. The order does not matter; sizes are in <see cref="Gear.Footprint"/>.</summary>
public enum GearKind { Bench, Island, Centrifuge, Freezer, ServerRack, GasCylinder, Tank, Desk, Gurney, Crate, Barrel, Shelf, GunRack, LabCart, Idol, Table, Planter, Container, Core, Locker }

public readonly record struct Cell(int X, int Y)
{
	public static readonly Cell[] Sides = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
	public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y);
	public static Cell operator *(Cell a, int k) => new(a.X * k, a.Y * k);
}

/// <summary>Floor tiles only: the walls stand around it.</summary>
public sealed class Room
{
	public required int Id; public required RoomKind Kind; public required int X, Y, W, H;
	/// <summary>doors on the way from the airlock</summary>
	public int Depth;
	public bool HasNest;
	/// <summary>height of its floor and of its ceiling above that</summary>
	public float Base, Tall = 3.2f;
	/// <summary>the corners are cut off by this many tiles; the first `Dais` rows in the north lie higher, so no door goes there</summary>
	public int Cut, Dais;
	public bool Hall;
	/// <summary>where the nest goes, if the middle is taken</summary>
	public Cell? Heart;
	public Cell Middle => Heart ?? new(X + W / 2, Y + H / 2);
	public bool Holds(Cell c) => c.X >= X && c.Y >= Y && c.X < X + W && c.Y < Y + H;
}

/// <summary>A gap of three tiles in a wall. <see cref="Out"/> points out of the room.</summary>
public sealed record Door(int Room, Cell Middle, Cell Out)
{
	public Cell Along => new(Out.Y, Out.X);
	public IEnumerable<Cell> Tiles => [Middle + Along * -1, Middle, Middle + Along];
}

public enum WayKind { Stairs, Lift, Ladder }
/// <summary>How one gets from a corridor to a room that lies higher or lower.</summary>
public sealed record Way(WayKind Kind, Cell At, Cell Up, float Low, float High);
/// <summary>A platform of three by three tiles. <see cref="Height"/> is where it is now; Game moves it.</summary>
public sealed class Lift { public required Cell Middle; public required float Low, High; public float Height; public bool Holds(Cell c) => Math.Abs(c.X - Middle.X) <= 1 && Math.Abs(c.Y - Middle.Y) <= 1; }

/// <summary>
/// A thing on the floor. <see cref="At"/> is its corner with the lowest X and Y, <see cref="Facing"/> the side people use.
/// <see cref="Alive"/>: the plague is in it. It looks like the others until somebody comes near.
/// </summary>
public sealed record Gear(GearKind Kind, Cell At, int W, int H, Cell Facing, bool Alive, uint Seed)
{
	public static (int Wide, int Deep) Footprint(GearKind k) => k switch
	{
		GearKind.Bench or GearKind.Desk or GearKind.Gurney or GearKind.Shelf or GearKind.GunRack => (2, 1),
		GearKind.Table => (2, 1), GearKind.Island or GearKind.Planter => (3, 1), GearKind.Tank => (2, 2), GearKind.Container => (4, 2), GearKind.Core => (4, 4), _ => (1, 1),
	};
	/// <summary>how high it is: one can see and shoot over what is lower than the eye</summary>
	public static float High(GearKind k) => k switch { GearKind.Core => 3.4f, GearKind.Container or GearKind.Tank => 2.3f, GearKind.ServerRack or GearKind.Freezer or GearKind.Idol or GearKind.Locker => 1.95f, GearKind.GunRack or GearKind.Shelf => 1.75f, GearKind.GasCylinder => 1.35f, _ => 0.9f };
	/// <summary>nothing the hero carries gets through this</summary>
	public static bool Solid(GearKind k) => k is GearKind.Container or GearKind.Core;
	/// <summary>the kinds that the plague can make walk</summary>
	public static bool CanLive(GearKind k) => k is GearKind.Centrifuge or GearKind.GasCylinder or GearKind.ServerRack or GearKind.LabCart;
	public IEnumerable<Cell> Tiles { get { for (var y = 0; y < H; y++) for (var x = 0; x < W; x++) yield return At + new Cell(x, y); } }
}

/// <summary>
/// One floor of the laboratory: tiles of one metre, +X east, +Y south. Made by <see cref="LabMaker"/>.
/// Every tile has one floor and one ceiling, so there is height (stairs, ladders, lifts, galleries, pits), but never a room above a room.
/// </summary>
public sealed class Lab(int width, int height)
{
	public readonly int Width = width, Height = height;
	private readonly Tile[] _tiles = new Tile[width * height];
	private readonly bool[] _blocked = new bool[width * height], _shut = new bool[width * height], _climb = new bool[width * height];
	private readonly float[] _floor = new float[width * height], _ceil = new float[width * height], _top = new float[width * height]; private readonly byte[] _ramp = new byte[width * height], _ladder = new byte[width * height]; private readonly Lift?[] _lift = new Lift?[width * height];
	public readonly List<Way> Ways = []; public readonly List<Lift> Lifts = [];
	public readonly List<Room> Rooms = []; public readonly List<Door> Doors = []; public readonly List<Gear> Gear = [];
	public Room Start => Rooms.First(r => r.Kind == RoomKind.Airlock);
	public Room Boss => Rooms.First(r => r.Kind == RoomKind.PatientZero);

	public bool Inside(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height;
	public int Index(Cell c) => c.Y * Width + c.X;
	public Tile this[Cell c] { get => Inside(c) ? _tiles[Index(c)] : Tile.Void; internal set => _tiles[Index(c)] = value; }
	public Tile this[int x, int y] => this[new Cell(x, y)];
	public bool Open(Cell c) => this[c] is Tile.Floor or Tile.Door;
	public bool Walkable(Cell c) => Open(c) && !_blocked[Index(c)];
	/// <summary>furniture, or a door that is locked</summary>
	public void Block(Cell c, bool on) { if (Inside(c)) _blocked[Index(c)] = on; }
	/// <summary>a door that is closed: stops shots and looks, but not feet, because it opens for them</summary>
	public void Shut(Cell c, bool on) { if (Inside(c)) _shut[Index(c)] = on; }
	public bool IsShut(Cell c) => Inside(c) && _shut[Index(c)];
	/// <summary>flat corridor floor with nothing on it</summary>
	public bool Hallway(Cell c) => this[c] == Tile.Floor && Walkable(c) && RoomAt(c) == null && RampAt(c) == null && LadderAt(c) == null && LiftAt(c) == null;
	public Room? RoomAt(Cell c) { foreach (var r in Rooms) if (r.Holds(c)) return r; return null; }

	// ---- height -------------------------------------------------------------------------------------------

	/// <summary>as high as feet go without help</summary>
	public const float Knee = 0.55f;
	internal void Shape(Cell c, float floor, float ceil) { var i = Index(c); _floor[i] = floor; _ceil[i] = ceil; }
	/// <summary>from here on the tile climbs half a metre towards that side</summary>
	internal void Ramp(Cell c, Cell up) => _ramp[Index(c)] = (byte)(1 + Array.IndexOf(Cell.Sides, up));
	internal void Ladder(Cell c, Cell up) { _ladder[Index(c)] = (byte)(1 + Array.IndexOf(Cell.Sides, up)); _climb[Index(c)] = _climb[Index(c + up)] = true; }
	internal void AddLift(Lift l) { Lifts.Add(l); for (var y = -2; y <= 2; y++) for (var x = -2; x <= 2; x++) { var c = l.Middle + new Cell(x, y); if (!Open(c)) continue; _climb[Index(c)] = true; if (l.Holds(c)) _lift[Index(c)] = l; } }
	internal void Top(Cell c, float high) => _top[Index(c)] = high;
	public Cell? RampAt(Cell c) => Inside(c) && _ramp[Index(c)] is > 0 and var r ? Cell.Sides[r - 1] : null;
	/// <summary>the side of the tile where a ladder leads up</summary>
	public Cell? LadderAt(Cell c) => Inside(c) && _ladder[Index(c)] is > 0 and var r ? Cell.Sides[r - 1] : null;
	public Lift? LiftAt(Cell c) => Inside(c) ? _lift[Index(c)] : null;
	public float Floor(Cell c) => !Inside(c) ? 0 : _lift[Index(c)]?.Height ?? _floor[Index(c)];
	public float Ceil(Cell c) => Inside(c) ? _ceil[Index(c)] : 0;
	/// <summary>the floor under a point, slopes included</summary>
	public float Ground(float x, float y)
	{
		var c = new Cell((int)MathF.Floor(x), (int)MathF.Floor(y)); return Floor(c) + Rise(c, x - c.X, y - c.Y);
	}
	private float Rise(Cell c, float u, float v) => RampAt(c) is { } up ? 0.5f * Math.Clamp(up.X > 0 ? u : up.X < 0 ? 1 - u : up.Y > 0 ? v : 1 - v, 0, 1) : 0;
	private float Edge(Cell c, Cell side) => Floor(c) + Rise(c, 0.5f + side.X * 0.5f, 0.5f + side.Y * 0.5f);
	/// <summary>Can somebody go from a tile to the one beside it? Ladders and lifts count as going. `drop`: jumping down is fine.</summary>
	public bool Step(Cell a, Cell b, bool drop = true)
	{
		if (!Walkable(b)) return false; if (_climb[Index(a)] && _climb[Index(b)]) return true;
		var d = new Cell(b.X - a.X, b.Y - a.Y); var up = Edge(b, d * -1) - Edge(a, d); return up <= 0.3f && (drop || up >= -0.3f);
	}

	/// <summary>
	/// Pushes a circle out of walls, furniture and steps that are too high for feet at height z. Used for everything that walks, instead of
	/// a physics engine: a hundred monsters cost next to nothing, and the same input always gives the same fight. `climbs`: ladders and shafts are no obstacle.
	/// </summary>
	public (float X, float Y) Push(float x, float y, float z, float r, bool climbs = false)
	{
		bool Free(Cell c, float px, float py) => Walkable(c) && ((climbs && _climb[Index(c)]) || Floor(c) + Rise(c, px - c.X, py - c.Y) <= z + Knee);
		for (var pass = 0; pass < 2; pass++)
			for (int cy = (int)MathF.Floor(y - r), ey = (int)MathF.Floor(y + r); cy <= ey; cy++)
				for (int cx = (int)MathF.Floor(x - r), ex = (int)MathF.Floor(x + r); cx <= ex; cx++)
				{
					float nx = Math.Clamp(x, cx, cx + 1), ny = Math.Clamp(y, cy, cy + 1); if (Free(new(cx, cy), nx, ny)) continue;
					float dx = x - nx, dy = y - ny, d2 = dx * dx + dy * dy;
					if (d2 >= r * r) continue;
					if (d2 > 1e-8f) { var d = MathF.Sqrt(d2); x = nx + dx / d * r; y = ny + dy / d * r; continue; }
					// the middle is inside the tile: leave by the nearest side that is free
					var best = float.MaxValue; var to = (x, y);
					foreach (var (s, dist, px, py) in new[] { (new Cell(-1, 0), x - cx, cx - r, y), (new Cell(1, 0), cx + 1 - x, cx + 1 + r, y), (new Cell(0, -1), y - cy, x, cy - r), (new Cell(0, 1), cy + 1 - y, x, cy + 1 + r) })
						if (dist < best && Free(new Cell(cx, cy) + s, px, py)) { best = dist; to = (px, py); }
					(x, y) = to;
				}
		return (x, y);
	}

	/// <summary>
	/// How far one gets, measured on the floor plan, from a point in a direction (dx, dy of length one, climbing by `slope` per metre)
	/// before something blocks: walls, closed doors, floors, ceilings, furniture unless `overGear`.
	/// </summary>
	public float Cast(float x, float y, float z, float dx, float dy, float slope, float max, bool overGear = false)
	{
		int cx = (int)MathF.Floor(x), cy = (int)MathF.Floor(y), sx = dx > 0 ? 1 : -1, sy = dy > 0 ? 1 : -1; var t = 0f;
		float tx = dx == 0 ? float.MaxValue : ((dx > 0 ? cx + 1 : cx) - x) / dx, ty = dy == 0 ? float.MaxValue : ((dy > 0 ? cy + 1 : cy) - y) / dy;
		float ix = dx == 0 ? float.MaxValue : MathF.Abs(1 / dx), iy = dy == 0 ? float.MaxValue : MathF.Abs(1 / dy);
		float Low(Cell c) => Floor(c) + (!overGear && _blocked[Index(c)] ? _top[Index(c)] : 0);
		while (true)
		{
			var c = new Cell(cx, cy); var next = MathF.Min(MathF.Min(tx, ty), max);
			if (slope < 0 && Open(c)) { var m = (t + next) / 2; var g = Low(c) + Rise(c, x + dx * m - cx, y + dy * m - cy); if (z + slope * next < g) return Math.Clamp((g - z) / slope, t, next); }
			if (slope > 0 && Open(c) && z + slope * next > Ceil(c)) return Math.Clamp((Ceil(c) - z) / slope, t, next);
			if (next >= max) return max;
			t = next; if (tx < ty) { tx += ix; cx += sx; } else { ty += iy; cy += sy; }
			c = new Cell(cx, cy); var h = z + slope * t; if (!Open(c) || IsShut(c) || h < Low(c) || h > Ceil(c)) return t;
		}
	}
	public bool Sees(float x, float y, float z, float tx, float ty, float tz, bool overGear = true)
	{
		float dx = tx - x, dy = ty - y, d = MathF.Sqrt(dx * dx + dy * dy); return d < 0.01f || Cast(x, y, z, dx / d, dy / d, (tz - z) / d, d, overGear) >= d - 0.001f;
	}
	/// <summary>Can feet go there in a straight line?</summary>
	public bool Walks(float x, float y, float tx, float ty)
	{
		float dx = tx - x, dy = ty - y, d = MathF.Sqrt(dx * dx + dy * dy); if (d < 0.01f) return true; var n = (int)MathF.Ceiling(d / 0.2f); var last = new Cell((int)MathF.Floor(x), (int)MathF.Floor(y));
		for (var i = 1; i <= n; i++)
		{
			var c = new Cell((int)MathF.Floor(x + dx * i / n), (int)MathF.Floor(y + dy * i / n)); if (c == last) continue; if (IsShut(c)) return false;
			if (c.X != last.X && c.Y != last.Y) { var m = new Cell(c.X, last.Y); if (!Step(last, m) || !Step(m, c)) return false; } else if (!Step(last, c)) return false; last = c;
		}
		return true;
	}
}
