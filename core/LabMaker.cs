namespace InsoHandS.Core;

/// <summary>
/// Seed and depth in, laboratory out. Some big halls and a handful of rooms are scattered, each on its own level.
/// It is played in first person, so everything is wide: 7 m between halls, 5 m elsewhere, and rooms with space to step aside in. All corridors lie at
/// height zero, so they may meet as they like; a room that is higher or lower gets stairs, a lift or a ladder right outside its door.
/// What a room is for decides its shape and what stands in it (<see cref="Layouts"/>). The idea of rooms with a job, and of stairs, lifts
/// and ladders as interchangeable connectors, comes from BadLevel / NoorLevel.
/// </summary>
public static class LabMaker
{
	private const int Gap = 11, Edge = 6; private const float Hallway = 3.2f, Street = 4.4f;
	private readonly record struct Box(int X, int Y, int W, int H) { public bool Holds(Cell c) => c.X >= X && c.Y >= Y && c.X < X + W && c.Y < Y + H; public Box Grow(int n) => new(X - n, Y - n, W + 2 * n, H + 2 * n); }
	private sealed class Plan { public readonly List<Box> Ways = [], Keep = []; public readonly Dictionary<Door, Cell> Ends = []; }

	public static Lab Make(ulong seed, int depth = 1)
	{
		for (ulong attempt = 0; attempt < 400; attempt++)
			if (Try(new Rng(seed * 1000003UL + attempt), depth) is { } lab) return lab;
		throw new InvalidOperationException($"No laboratory for seed {seed}");
	}

	private static Lab? Try(Rng rng, int depth)
	{
		var lab = new Lab(160, 134); var plan = new Plan();
		bool Place(RoomKind kind, int w, int h, int cut = 0, float tall = 3.2f, bool hall = false, int dais = 0, params float[] levels)
		{
			// of a few places that are free, the one nearest to everybody else: nobody comes here for the corridors
			(int X, int Y)? best = null; var least = double.MaxValue; var found = 0;
			for (var i = 0; i < 200 && found < 9; i++)
			{
				int x = rng.Int(Edge, lab.Width - Edge - w), y = rng.Int(Edge, lab.Height - Edge - h);
				if (lab.Rooms.Any(r => x < r.X + r.W + Gap && r.X < x + w + Gap && y < r.Y + r.H + Gap && r.Y < y + h + Gap)) continue;
				found++; double fx = x + w / 2.0 - lab.Width / 2.0, fy = y + h / 2.0 - lab.Height / 2.0, far = Math.Sqrt(fx * fx + fy * fy) * 0.5 + lab.Rooms.Sum(r => Math.Sqrt(Math.Pow(x + w / 2.0 - r.Middle.X, 2) + Math.Pow(y + h / 2.0 - r.Middle.Y, 2))) / Math.Max(1, lab.Rooms.Count); if (far < least) { least = far; best = (x, y); }
			}
			if (best is { } at) { lab.Rooms.Add(new Room { Id = lab.Rooms.Count, Kind = kind, X = at.X, Y = at.Y, W = w, H = h, Cut = cut, Tall = tall, Hall = hall, Dais = dais, Base = rng.Pick(levels) }); return true; }
			return false;
		}
		if (!Place(RoomKind.PatientZero, 34, 28, 6, 8, true, 0, -3, -4)) return null;
		if (!Place(RoomKind.Atrium, 36, 26, 6, 7.5f, true, 8, 0, 0, -3)) return null; // the heart of the place, always
		RoomKind[] halls = [RoomKind.Reactor, RoomKind.LoadingBay, RoomKind.Hydroponics, RoomKind.Canteen]; rng.Shuffle(halls);
		foreach (var k in halls.Take(3))
			if (!(k switch
			{
				RoomKind.Reactor => Place(k, 32, 28, 6, 7, true, 0, -3, 0, 3), RoomKind.LoadingBay => Place(k, 38, 26, 0, 6.5f, true, 7, 0, 3),
				RoomKind.Hydroponics => Place(k, 30, 22, 2, 5, true, 0, 0, 3, -3), _ => Place(k, 26, 20, 0, 4.4f, true, 0, 0, 3),
			})) return null;
		var want = lab.Rooms.Count + Math.Min(4 + depth / 2, 7); while (lab.Rooms.Count < want && Place(RoomKind.BioLab, rng.Int(14, 20), rng.Int(12, 16), 0, 3.7f, false, 0, 0, 0, 3, -3)) { }
		if (lab.Rooms.Count < 9) return null;

		foreach (var r in lab.Rooms)
		{
			for (var y = 0; y < r.H; y++) for (var x = 0; x < r.W; x++)
				{ int u = Math.Min(x, r.W - 1 - x), v = Math.Min(y, r.H - 1 - y); if (u + v < r.Cut) continue; var c = new Cell(r.X + x, r.Y + y); lab[c] = Tile.Floor; lab.Shape(c, r.Base, r.Base + r.Tall); }
			if (r.Kind == RoomKind.Reactor) r.Heart = new(r.X + r.W / 2, r.Y + r.H - 5);
		}
		if (!Join(lab, plan, rng)) return null;
		if (Enum.GetValues<WayKind>().Any(k => lab.Ways.All(w => w.Kind != k))) return null; // one of each, always
		Walls(lab); if (!Cast(lab, rng)) return null;
		foreach (var room in lab.Rooms) new Layouts(lab, room, rng, depth).Fill(); Cover(lab, rng);
		return lab.Gear.Count(g => g.Alive) >= 5 ? lab : null; // a quiet laboratory is a boring one
	}

	// ---- corridors ----------------------------------------------------------------------------------------

	/// <summary>the shortest set of corridors that reaches everybody, and a few more, because a tree is boring to run through</summary>
	private static bool Join(Lab lab, Plan plan, Rng rng)
	{
		static int Far(Room a, Room b) => Math.Abs(a.Middle.X - b.Middle.X) + Math.Abs(a.Middle.Y - b.Middle.Y);
		var links = new List<(Room A, Room B)>(); var done = new List<Room> { lab.Rooms[1] };
		while (done.Count < lab.Rooms.Count)
		{
			var (a, b) = (from x in done from y in lab.Rooms where !done.Contains(y) && (x.Id != 0 || done.Count == 1) orderby Far(x, y), x.Id, y.Id select (x, y)).First();
			links.Add((a, b)); done.Add(b);
		}
		var more = (from x in lab.Rooms from y in lab.Rooms where x.Id < y.Id && x.Id != 0 && !links.Any(l => (l.A == x && l.B == y) || (l.A == y && l.B == x)) orderby Far(x, y) select (x, y)).Take(7).ToList();
		var must = links.Count; foreach (var l in more) if (rng.Chance(0.75f)) links.Add(l);

		var middle = new HashSet<Cell>();
		for (var i = 0; i < links.Count; i++)
		{
			var (a, b) = links[i]; if (DoorTo(lab, plan, a, b, rng) is not { } from || DoorTo(lab, plan, b, a, rng) is not { } to) { if (i < must) return false; continue; }
			if (Path(lab, plan, plan.Ends[from], plan.Ends[to], middle) is not { } path) { if (i < must) return false; continue; }
			var street = a.Hall && b.Hall; var wide = street ? 3 : 2; foreach (var c in path) middle.Add(c);
			foreach (var c in path) for (var y = -wide; y <= wide; y++) for (var x = -wide; x <= wide; x++)
					{ var n = c + new Cell(x, y); if (lab[n] != Tile.Void || !lab.Rooms.All(r => n.X < r.X - 1 || n.Y < r.Y - 1 || n.X > r.X + r.W || n.Y > r.Y + r.H) || plan.Keep.Any(k => k.Holds(n))) continue; lab[n] = Tile.Floor; lab.Shape(n, 0, street ? Street : Hallway); }
		}
		// a door whose corridor never came leads nowhere
		foreach (var d in lab.Doors) { if (!lab.Open(plan.Ends[d])) return false; foreach (var t in d.Tiles) { lab[t] = Tile.Door; lab.Shape(t, lab.Rooms[d.Room].Base, lab.Rooms[d.Room].Base + 2.3f); } }
		return true;
	}

	/// <summary>In the wall that looks towards the other room, or else in another one. A door that is there already is used again.</summary>
	private static Door? DoorTo(Lab lab, Plan plan, Room r, Room other, Rng rng)
	{
		int dx = other.Middle.X - r.Middle.X, dy = other.Middle.Y - r.Middle.Y; var across = new Cell(dx < 0 ? -1 : 1, 0); var along = new Cell(0, dy < 0 ? -1 : 1);
		var first = Math.Abs(dx) * r.H > Math.Abs(dy) * r.W; Cell[] sides = [first ? across : along, first ? along : across, first ? along * -1 : across * -1, first ? across * -1 : along * -1];
		foreach (var o in sides)
		{
			if (r.Dais > 0 && o.Y < 0) continue; if (lab.Doors.Find(d => d.Room == r.Id && d.Out == o) is { } old) return old;
			for (var i = 0; i < 4; i++)
			{
				var m = Math.Max(2, r.Cut + 1); var at = o.X != 0 ? new Cell(o.X > 0 ? r.X + r.W : r.X - 1, rng.Int(r.Y + Math.Max(m, r.Dais + 1), r.Y + r.H - 1 - m)) : new Cell(rng.Int(r.X + m, r.X + r.W - 1 - m), o.Y > 0 ? r.Y + r.H : r.Y - 1);
				var door = new Door(r.Id, at, o); if (!Climb(lab, plan, door, r, rng)) continue; lab.Doors.Add(door); return door;
			}
		}
		return null;
	}

	/// <summary>What lies between a door and the corridors at height zero. The kind that the laboratory has least of goes first.</summary>
	private static bool Climb(Lab lab, Plan plan, Door d, Room r, Rng rng)
	{
		Box Rows(int from, int to, int side) { Cell a = d.Middle + d.Out * from + d.Along * -side, b = d.Middle + d.Out * to + d.Along * side; int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y); return new(x, y, Math.Abs(a.X - b.X) + 1, Math.Abs(a.Y - b.Y) + 1); }
		bool Clear(int length)
		{
			var z = Rows(1, length + 4, 4); if (z.X < 1 || z.Y < 1 || z.X + z.W >= lab.Width - 1 || z.Y + z.H >= lab.Height - 1) return false;
			for (var y = z.Y; y < z.Y + z.H; y++) for (var x = z.X; x < z.X + z.W; x++) if (lab.Open(new(x, y))) return false;
			return !plan.Ways.Any(w => w.X < z.X + z.W && z.X < w.X + w.W && w.Y < z.Y + z.H && z.Y < w.Y + w.H);
		}
		var h = r.Base; if (h == 0) { if (!Clear(1)) return false; plan.Ends[d] = d.Middle + d.Out * 2; return true; }
		var order = Enum.GetValues<WayKind>().OrderBy(k => lab.Ways.Count(w => w.Kind == k)).ThenBy(_ => rng.Unit()).ToList(); if (r.Hall && r.Kind != RoomKind.PatientZero) order = [.. order.OrderBy(k => k == WayKind.Ladder)]; // nobody carries a container up a ladder
		foreach (var kind in order)
		{
			var length = kind switch { WayKind.Stairs => (int)MathF.Round(MathF.Abs(h) * 2), WayKind.Lift => 4, _ => 3 }; if (!Clear(length)) continue;
			void Row(int k, float floor, float ceil) { for (var s = -1; s <= 1; s++) { var c = d.Middle + d.Out * k + d.Along * s; lab[c] = Tile.Floor; lab.Shape(c, floor, ceil); } }
			float low = Math.Min(h, 0), high = Math.Max(h, 0); var up = h > 0 ? d.Out * -1 : d.Out; var at = d.Middle + d.Out;
			switch (kind)
			{
				case WayKind.Stairs:
					for (var k = 1; k <= length; k++) { var f = h > 0 ? h - 0.5f * k : h + 0.5f * (k - 1); Row(k, f, f + 3.3f); for (var s = -1; s <= 1; s++) lab.Ramp(d.Middle + d.Out * k + d.Along * s, up); } break;
				case WayKind.Lift: Row(1, h, h + Hallway); for (var k = 2; k <= 4; k++) Row(k, low, high + Hallway); at = d.Middle + d.Out * 3; break;
				default: // the ladder hangs on the riser between the lower and the upper part
					Row(1, h, h + Hallway); Row(2, h, (h > 0 ? h : 0) + Hallway); Row(3, 0, high + Hallway); at = d.Middle + d.Out * (h > 0 ? 3 : 2); break;
			}
			if (kind != WayKind.Lift) { if (kind == WayKind.Ladder) lab.Ladder(at, up); }
			else
			{
				// the corridor in front of the shaft is not there yet, but it has to be, or nobody can get on
				for (var s = -1; s <= 1; s++) { var c = d.Middle + d.Out * 5 + d.Along * s; lab[c] = Tile.Floor; lab.Shape(c, 0, Hallway); }
				lab.AddLift(new Lift { Middle = at, Low = low, High = high, Height = 0 });
			}
			lab.Ways.Add(new(kind, at, up, low, high)); plan.Ways.Add(Rows(1, length, 4)); plan.Keep.Add(Rows(1, length, 2)); plan.Ends[d] = d.Middle + d.Out * (length + 2); return true;
		}
		return false;
	}

	private static List<Cell>? Path(Lab lab, Plan plan, Cell from, Cell to, HashSet<Cell> used)
	{
		// three tiles to walls that belong to somebody: two for the widest corridor, one for its own wall
		bool Free(Cell c) => c.X >= 4 && c.Y >= 4 && c.X < lab.Width - 4 && c.Y < lab.Height - 4 && !plan.Ways.Any(w => w.Holds(c)) && !lab.Rooms.Any(r => c.X >= r.X - 4 && c.Y >= r.Y - 4 && c.X < r.X + r.W + 4 && c.Y < r.Y + r.H + 4);
		// tiles beside each other count three, tiles in a corridor that exists one; the direction is part of the state, so that corners cost something
		var cost = new Dictionary<(Cell, int), int>(); var back = new Dictionary<(Cell, int), (Cell, int)>(); var todo = new PriorityQueue<(Cell C, int Dir), int>();
		for (var d = 0; d < 4; d++) { cost[(from, d)] = 0; todo.Enqueue((from, d), 0); }
		bool Near(Cell c, Cell end) => Math.Abs(c.X - end.X) + Math.Abs(c.Y - end.Y) <= 3 && !plan.Ways.Any(w => w.Holds(c)) && !lab.Rooms.Any(r => c.X >= r.X - 2 && c.Y >= r.Y - 2 && c.X < r.X + r.W + 2 && c.Y < r.Y + r.H + 2); // just outside a door it is always tight
		while (todo.TryDequeue(out var s, out var p))
		{
			if (s.C == to) { var path = new List<Cell> { to }; while (back.TryGetValue(s, out var b)) { s = b; path.Add(s.C); } return path; }
			if (p > cost[s]) continue;
			for (var d = 0; d < 4; d++)
			{
				var n = s.C + Cell.Sides[d]; if (n != to && !Free(n) && !Near(n, from) && !Near(n, to)) continue;
				var c = p + (used.Contains(n) ? 1 : 3) + (d == s.Dir ? 0 : 4);
				if (cost.TryGetValue((n, d), out var old) && old <= c) continue;
				cost[(n, d)] = c; back[(n, d)] = s; todo.Enqueue((n, d), c);
			}
		}
		return null;
	}

	/// <summary>Things left standing along the corridors: something to duck behind, some of it explosive. Only against straight walls with room to pass.</summary>
	private static void Cover(Lab lab, Rng rng)
	{
		var last = new List<Cell>();
		for (var y = 1; y < lab.Height - 1; y++) for (var x = 1; x < lab.Width - 1; x++)
			{
				var c = new Cell(x, y); if (lab[c] != Tile.Floor || lab.RoomAt(c) != null || !rng.Chance(0.14f) || last.Any(o => Math.Abs(o.X - x) + Math.Abs(o.Y - y) < 5)) continue;
				foreach (var side in Cell.Sides)
				{
					var along = new Cell(side.Y, side.X); bool Fits() { for (var k = -2; k <= 2; k++) { if (lab[c + side + along * k] != Tile.Wall) return false; for (var i = 0; i < 4; i++) { var n = c + side * -i + along * k; if (lab[n] != Tile.Floor || !lab.Walkable(n) || lab.RoomAt(n) != null || lab.Floor(n) != 0 || lab.LiftAt(n) != null || lab.RampAt(n) != null || lab.LadderAt(n) != null) return false; } } return true; }
					if (!Fits()) continue; var kind = rng.Pick([GearKind.Crate, GearKind.Crate, GearKind.Barrel, GearKind.GasCylinder, GearKind.LabCart, GearKind.Locker, GearKind.Freezer]); if (Gear.Footprint(kind) != (1, 1)) kind = GearKind.Crate; var g = new Gear(kind, c, 1, 1, side * -1, false, (uint)rng.Bits()); lab.Block(c, true); lab.Top(c, Gear.High(kind)); lab.Gear.Add(g); last.Add(c); break;
				}
			}
	}

	private static void Walls(Lab lab)
	{
		for (var y = 0; y < lab.Height; y++) for (var x = 0; x < lab.Width; x++)
			{
				var c = new Cell(x, y); if (lab[c] != Tile.Void) continue;
				for (var i = 0; i < 9; i++) if (lab.Open(c + new Cell(i % 3 - 1, i / 3 - 1))) { lab[c] = Tile.Wall; break; }
			}
	}

	/// <summary>the airlock is as far from the boss as a small room gets, the other small ones are dealt out, and every third room has a nest</summary>
	private static bool Cast(Lab lab, Rng rng)
	{
		var flow = new Flow(lab); flow.Fill(lab.Rooms[0].Middle, int.MaxValue - 1, false); if (lab.Rooms.Any(r => flow.Steps(r.Middle) == Flow.Never)) return false;
		var start = lab.Rooms.Where(r => !r.Hall).MaxBy(r => flow.Steps(r.Middle))!; start.Kind = RoomKind.Airlock;
		flow.Fill(start.Middle, int.MaxValue - 1, false);
		var rest = lab.Rooms.Where(r => r.Id != 0 && r != start).OrderBy(r => flow.Steps(r.Middle)).ToList();
		var deck = new List<RoomKind>(); RoomKind[] kinds = [RoomKind.BioLab, RoomKind.Servers, RoomKind.Containment, RoomKind.ChemStore, RoomKind.Surgery, RoomKind.Armoury];
		foreach (var r in rest.Where(r => !r.Hall)) { if (deck.Count == 0) { deck.AddRange(kinds); rng.Shuffle(deck); } r.Kind = deck[^1]; deck.RemoveAt(deck.Count - 1); }
		for (var i = 0; i < rest.Count; i++) { rest[i].Depth = i + 1; rest[i].HasNest = i % 3 == 2; }
		lab.Rooms[0].Depth = rest.Count + 1; return true;
	}
}
