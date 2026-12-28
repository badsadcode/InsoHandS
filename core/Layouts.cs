namespace InsoHandS.Core;

/// <summary>
/// What a room is for. Each kind has its own floor plan: cells for containment, bays for surgery, aisles for servers, a pit for the reactor.
/// Nothing here can cut a room in two: every wall and every piece of furniture is taken back if somebody could no longer get past it.
/// </summary>
internal sealed class Layouts(Lab lab, Room room, Rng rng, int depth)
{
	private readonly HashSet<Cell> _keep = []; private readonly Dictionary<GearKind, int> _living = [];
	private float Alive => room.Kind is RoomKind.Airlock or RoomKind.PatientZero ? 0 : Math.Min(0.6f, 0.25f + 0.05f * depth);
	private static readonly Cell North = new(0, -1), South = new(0, 1), East = new(1, 0), West = new(-1, 0);
	private Cell C(int x, int y) => new(room.X + x, room.Y + y);

	public void Fill()
	{
		// nothing where people come in, and nothing where the nest or the hero will be
		foreach (var d in lab.Doors.Where(d => d.Room == room.Id)) for (var i = 1; i <= 3; i++) foreach (var t in d.Tiles) _keep.Add(t + d.Out * -i);
		for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++) _keep.Add(room.Middle + new Cell(x, y));
		int w = room.W, h = room.H;
		switch (room.Kind)
		{
			case RoomKind.Atrium: // arrive, look up, feel small: a gallery over a plaza with columns
				Raise(0, 0, w, 4, 2); foreach (var x in (int[])[8, w - 11]) Slope(x, 4, 3, 4, North, 0);
				foreach (var x in (int[])[7, w - 9]) foreach (var y in (int[])[10, h - 5]) Pillar(x, y, 2, 2);
				foreach (var x in (int[])[w / 2 - 3, w / 2 - 1, w / 2 + 1]) Put(GearKind.Desk, C(x, 5), South);
				foreach (var y in (int[])[12, h - 3]) foreach (var x in (int[])[w / 2 - 6, w / 2 - 1, w / 2 + 4]) Put(GearKind.Planter, C(x, y), South);
				foreach (var x in (int[])[3, w - 4]) Put(GearKind.Idol, C(x, h / 2 + 2), South); Row(GearKind.Shelf, 6, 0, w - 12, 2, South, 0.6f); Row(GearKind.Table, 3, h / 2, 4, 1, South, 0.6f); Row(GearKind.Table, w - 7, h / 2, 4, 1, South, 0.6f); Scatter(5, GearKind.LabCart, GearKind.Crate, GearKind.GasCylinder);
				break;
			case RoomKind.Reactor: // a pit with the core in it, and consoles that look at it
				Raise(8, 3, 16, 16, -1); Slope(14, 3, 4, 2, North, -1); Slope(14, 17, 4, 2, South, -1); Slope(8, 9, 2, 4, West, -1); Slope(22, 9, 2, 4, East, -1); Put(GearKind.Core, C(14, 9), South);
				foreach (var x in (int[])[4, w - 5]) foreach (var y in (int[])[7, 15]) Pillar(x, y, 1, 1);
				Row(GearKind.Desk, 8, 20, 5, 2, North, 1); Row(GearKind.Desk, 19, 20, 5, 2, North, 1); Row(GearKind.ServerRack, 8, 0, 16, 1, South, 0.7f); Edges(0.4f, GearKind.GasCylinder, GearKind.Desk, GearKind.ServerRack, GearKind.Barrel); Scatter(5, GearKind.GasCylinder, GearKind.LabCart, GearKind.Barrel);
				break;
			case RoomKind.LoadingBay: // a dock along the wall, and containers to get lost between
				Raise(0, 0, w, 5, 1); foreach (var x in (int[])[5, w - 8]) Slope(x, 5, 3, 2, North, 0); Row(GearKind.Shelf, 1, 0, w - 2, 2, South, 0.8f); for (var x = 2; x < w - 2; x += rng.Int(2, 4)) Put(rng.Pick([GearKind.Crate, GearKind.Barrel, GearKind.Crate]), C(x, rng.Int(2, 3)), South);
				for (var y = 9; y < h - 3; y += 6) for (var x = rng.Int(1, 4); x < w - 4; x += rng.Int(8, 11)) { if (rng.Chance(0.75f)) Put(GearKind.Container, C(x, y), rng.Chance(0.5f) ? South : North); else Put(GearKind.Container, C(x, y - 1), East, true); Put(GearKind.Crate, C(x + 4, y + rng.Int(0, 1)), South); }
				Scatter(10, GearKind.Crate, GearKind.Barrel, GearKind.GasCylinder, GearKind.LabCart, GearKind.Crate);
				break;
			case RoomKind.Hydroponics: // rows of beds. Something has been watering them
				for (var y = 3; y < h - 3; y += 4) for (var x = 3; x + 3 <= w - 3; x += 4) if (Math.Abs(x + 1.5f - w / 2f) > 3 && rng.Chance(0.88f)) Put(GearKind.Planter, C(x, y), South);
				foreach (var y in (int[])[5, 14]) { Put(GearKind.Tank, C(0, y), East); Put(GearKind.Tank, C(w - 2, y), West); } Edges(0.35f, GearKind.Shelf, GearKind.Barrel, GearKind.GasCylinder); Scatter(4, GearKind.LabCart, GearKind.Centrifuge, GearKind.GasCylinder);
				break;
			case RoomKind.Canteen:
				Row(GearKind.Bench, 3, 0, w - 8, 2, South, 1); Put(GearKind.Freezer, C(w - 4, 0), South); Put(GearKind.Freezer, C(w - 3, 0), South);
				for (var y = 5; y < h - 3; y += 4) for (var x = 4; x < w - 5; x += 5) if (rng.Chance(0.8f)) Put(GearKind.Table, C(x + (rng.Chance(0.2f) ? 1 : 0), y), South);
				Edges(0.3f, GearKind.Locker, GearKind.Shelf, GearKind.Barrel); Scatter(5, GearKind.LabCart, GearKind.LabCart, GearKind.GasCylinder, GearKind.Centrifuge);
				break;
			case RoomKind.PatientZero: // room to run, and things to run round
				foreach (var x in (int[])[8, w - 10]) foreach (var y in (int[])[7, h - 9]) Pillar(x, y, 2, 2); Edges(0.6f, GearKind.Tank, GearKind.Idol, GearKind.Tank, GearKind.Barrel);
				break;
			case RoomKind.BioLab: // an office behind a partition, and benches in rows
				{
					var left = rng.Chance(0.5f); int ox = left ? 0 : w - 4; var wall = new List<Cell>(); for (var i = 0; i < 5; i++) if (i != 2) wall.Add(C(left ? 4 : w - 5, i)); for (var i = 0; i < 4; i++) wall.Add(C(ox + i, 4)); if (Wall(wall)) { Put(GearKind.Desk, C(ox + 1, 1), South); Put(GearKind.Locker, C(left ? 0 : w - 1, 3), left ? East : West); }
					for (var y = 7; y < h - 3; y += 4) for (var x = 3; x + 3 <= w - 2; x += 6) Put(GearKind.Island, C(x, y), South); Edges(0.65f, GearKind.Bench, GearKind.Freezer, GearKind.Centrifuge, GearKind.Shelf, GearKind.LabCart); break;
				}
			case RoomKind.Servers: // aisles, with one way through the middle
				for (var y = 3; y < h - 2; y += 4) for (var x = 2; x < w - 2; x++) if (Math.Abs(x - w / 2) > 1) Put(GearKind.ServerRack, C(x, y), South); Edges(0.25f, GearKind.Desk, GearKind.GasCylinder, GearKind.LabCart);
				break;
			case RoomKind.Containment: // cells left and right of a passage. The doors are gone
				foreach (var top in (bool[])[true, false]) for (var x = 3; x < w; x += 4) Wall([C(x, top ? 0 : h - 1), C(x, top ? 1 : h - 2), C(x, top ? 2 : h - 3)]);
				foreach (var top in (bool[])[true, false]) for (var x = 0; x + 3 <= w; x += 4) { var u = rng.Unit(); var y = top ? 0 : h - 2; if (u < 0.55f) Put(GearKind.Tank, C(x, y), top ? South : North); else if (u < 0.7f) Put(GearKind.Idol, C(x + 1, top ? 0 : h - 1), top ? South : North); else Put(GearKind.Gurney, C(x, top ? 0 : h - 1), top ? South : North); }
				Scatter(3, GearKind.LabCart, GearKind.GasCylinder, GearKind.LabCart);
				break;
			case RoomKind.ChemStore: // shelves in aisles, and what did not fit on them
				for (var y = 3; y < h - 3; y += 4) for (var x = 3; x + 2 <= w - 3; x += 2) if (Math.Abs(x + 1 - w / 2) > 1 && rng.Chance(0.85f)) Put(GearKind.Shelf, C(x, y), South); Edges(0.6f, GearKind.GasCylinder, GearKind.Barrel, GearKind.Crate, GearKind.GasCylinder); Scatter(3, GearKind.Centrifuge, GearKind.GasCylinder);
				break;
			case RoomKind.Surgery: // bays with a bed each, and one table under the light
				for (var x = 3; x < w - 1; x += 4) Wall([C(x, 0), C(x, 1)]); for (var x = 0; x + 2 <= w; x += 4) { Put(GearKind.Gurney, C(x, 0), South); Put(GearKind.LabCart, C(x + 2, 1), South); }
				foreach (var x in (int[])[w / 2 - 4, w / 2 + 2]) Put(GearKind.Gurney, C(x, h / 2 + 1), South); Put(GearKind.Idol, C(w / 2, h - 2), North); Edges(0.45f, GearKind.Freezer, GearKind.Bench, GearKind.GasCylinder);
				break;
			case RoomKind.Armoury:
				Edges(0.75f, GearKind.GunRack, GearKind.Locker, GearKind.GunRack, GearKind.LabCart); for (var x = 3; x < w - 3; x++) if (Math.Abs(x - w / 2) > 1) foreach (var y in (int[])[3, h - 4]) if (rng.Chance(0.75f)) Put(GearKind.Crate, C(x, y), South);
				break;
			default: // the airlock: lockers, a bench to change on
				Row(GearKind.Locker, 1, 0, w - 2, 1, South, 0.75f); Put(GearKind.Table, C(2, h - 3), South); Put(GearKind.Table, C(w - 4, h - 3), South); Edges(0.3f, GearKind.Crate, GearKind.Desk, GearKind.Shelf);
				break;
		}
	}

	// ---- height -------------------------------------------------------------------------------------------

	/// <summary>a part of the floor lies higher, or lower</summary>
	private void Raise(int x, int y, int w, int h, float by) { for (var j = y; j < y + h; j++) for (var i = x; i < x + w; i++) if (lab.Open(C(i, j))) lab.Shape(C(i, j), room.Base + by, room.Base + room.Tall); }
	/// <summary>A slope that climbs towards a side, half a metre a tile, from `low` (counted from the floor of the room).</summary>
	private void Slope(int x, int y, int w, int h, Cell up, float low)
	{
		for (var j = 0; j < h; j++) for (var i = 0; i < w; i++) { var k = up.Y < 0 ? h - 1 - j : up.Y > 0 ? j : up.X < 0 ? w - 1 - i : i; var c = C(x + i, y + j); lab.Shape(c, room.Base + low + 0.5f * k, room.Base + room.Tall); lab.Ramp(c, up); _keep.Add(c); }
		// and room to get on and off
		for (var j = -1; j <= h; j++) for (var i = -1; i <= w; i++) if (up.Y != 0 ? i >= 0 && i < w : j >= 0 && j < h) _keep.Add(C(x + i, y + j));
	}

	// ---- walls and things ---------------------------------------------------------------------------------

	private void Pillar(int x, int y, int w, int h) { var l = new List<Cell>(); for (var j = 0; j < h; j++) for (var i = 0; i < w; i++) l.Add(C(x + i, y + j)); Wall(l); }
	private bool Wall(List<Cell> cells)
	{
		if (cells.Any(c => !room.Holds(c) || !lab.Walkable(c) || _keep.Contains(c))) return false; foreach (var c in cells) lab[c] = Tile.Wall;
		if (Whole()) return true; foreach (var c in cells) lab[c] = Tile.Floor; return false;
	}
	private bool Put(GearKind kind, Cell at, Cell facing, bool turned = false)
	{
		if (kind == GearKind.Idol && _living.GetValueOrDefault(kind) >= 2) return false; var (w, h) = Gear.Footprint(kind); if (turned || facing.X != 0) (w, h) = (h, w);
		var g = new Gear(kind, at, w, h, facing, Gear.CanLive(kind) && rng.Chance(Alive) && _living.GetValueOrDefault(kind) < (room.Hall ? 3 : 2), (uint)rng.Bits()); // two of a kind are a surprise, eight are a queue
		foreach (var t in g.Tiles) if (!room.Holds(t) || !lab.Walkable(t) || _keep.Contains(t) || lab.Floor(t) != lab.Floor(at)) return false;
		foreach (var t in g.Tiles) { lab.Block(t, true); lab.Top(t, Gear.High(kind)); }
		if (!Whole()) { foreach (var t in g.Tiles) lab.Block(t, false); return false; }
		lab.Gear.Add(g); if (g.Alive || kind == GearKind.Idol) _living[kind] = _living.GetValueOrDefault(kind) + 1; return true;
	}
	private void Row(GearKind kind, int x, int y, int length, int wide, Cell facing, float share) { for (var i = 0; i + wide <= length; i += wide) if (rng.Chance(share)) Put(kind, C(x + i, y), facing); }
	private void Scatter(int n, params GearKind[] kinds) { for (var i = 0; i < n * 3 && n > 0; i++) if (Put(rng.Pick(kinds), C(rng.Int(1, room.W - 2), rng.Int(1, room.H - 2)), rng.Pick([South, East, West]))) n--; }
	/// <summary>along the walls, with their backs to them</summary>
	private void Edges(float share, params GearKind[] kinds)
	{
		foreach (var side in Cell.Sides)
		{
			var length = side.X != 0 ? room.H : room.W;
			for (var i = rng.Int(0, 1); i < length;)
			{
				var kind = rng.Pick(kinds); var (wide, deep) = Gear.Footprint(kind); if (i + wide > length) break;
				var at = side switch { (0, -1) => C(i, 0), (0, 1) => C(i, room.H - deep), (-1, 0) => C(0, i), _ => C(room.W - deep, i) };
				if (rng.Chance(share)) Put(kind, at, side * -1); i += wide + (rng.Chance(0.3f) ? 1 : 0);
			}
		}
	}

	/// <summary>Can one still walk from any free tile of the room to any other, and back, without jumping?</summary>
	private bool Whole()
	{
		var free = new List<Cell>(); for (var y = room.Y; y < room.Y + room.H; y++) for (var x = room.X; x < room.X + room.W; x++) if (lab.Walkable(new(x, y))) free.Add(new(x, y));
		if (free.Count == 0) return false;
		var seen = new HashSet<Cell> { free[0] }; var todo = new Stack<Cell>(seen);
		while (todo.TryPop(out var c)) foreach (var d in Cell.Sides) { var n = c + d; if (room.Holds(n) && lab.Walkable(n) && lab.Step(c, n, false) && seen.Add(n)) todo.Push(n); }
		return seen.Count == free.Count;
	}
}
