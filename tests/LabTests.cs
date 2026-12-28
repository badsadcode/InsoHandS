using InsoHandS.Core;
using Xunit;

public class LabTests
{
	private static IEnumerable<(ulong Seed, int Depth, Lab Lab)> Many() { for (ulong s = 1; s <= 150; s++) { var d = 1 + (int)(s % 6); yield return (s, d, LabMaker.Make(s, d)); } }

	[Fact] public void Every_room_can_be_reached_with_the_furniture_in_place()
	{
		foreach (var (seed, _, lab) in Many())
		{
			var flow = new Flow(lab); flow.Fill(lab.Start.Middle, int.MaxValue - 1, false); // without jumping down: what one can enter, one can leave
			for (var y = 0; y < lab.Height; y++) for (var x = 0; x < lab.Width; x++) { var c = new Cell(x, y); if (lab.Walkable(c)) Assert.True(flow.Steps(c) != Flow.Never, $"seed {seed}: {c} is cut off"); }
			foreach (var r in lab.Rooms) Assert.True(lab.Walkable(r.Middle), $"seed {seed}: something stands in the middle of {r.Kind}");
		}
	}
	[Fact] public void The_outside_is_walled_off()
	{
		foreach (var (seed, _, lab) in Many())
			for (var y = 0; y < lab.Height; y++) for (var x = 0; x < lab.Width; x++) if (lab.Open(new(x, y))) foreach (var d in Cell.Sides) Assert.True(lab[new Cell(x, y) + d] != Tile.Void, $"seed {seed}: hole at {x},{y}");
	}
	[Fact] public void Same_seed_same_laboratory()
	{
		string Print(Lab l) => string.Join(";", l.Gear) + string.Join(";", l.Doors) + string.Join(";", l.Rooms.Select(r => (r.Kind, r.X, r.Y, r.W, r.H)));
		Assert.Equal(Print(LabMaker.Make(7, 2)), Print(LabMaker.Make(7, 2))); Assert.NotEqual(Print(LabMaker.Make(7, 2)), Print(LabMaker.Make(8, 2)));
	}
	[Fact] public void There_is_something_to_fight()
	{
		foreach (var (seed, _, lab) in Many()) { Assert.True(lab.Gear.Count(g => g.Alive) >= 5, $"seed {seed}: {lab.Gear.Count(g => g.Alive)} alive"); Assert.True(lab.Rooms.Count(r => r.HasNest) >= 1, $"seed {seed}: no nest"); Assert.Single(lab.Rooms, r => r.Kind == RoomKind.PatientZero); }
	}
	[Fact] public void Nobody_ends_up_in_a_wall()
	{
		var lab = LabMaker.Make(3); var rng = new Rng(1); float x = lab.Start.Middle.X + 0.5f, y = lab.Start.Middle.Y + 0.5f;
		for (var i = 0; i < 20000; i++) { (x, y) = lab.Push(x + rng.Range(-0.3f, 0.3f), y + rng.Range(-0.3f, 0.3f), lab.Ground(x, y), 0.35f); Assert.True(lab.Walkable(new((int)MathF.Floor(x), (int)MathF.Floor(y))), $"step {i}: {x},{y}"); }
	}
	[Fact] public void A_shot_stops_at_the_wall()
	{
		var lab = LabMaker.Make(3); var r = lab.Boss; float y = r.Middle.Y + 0.5f, x = r.Middle.X + 0.5f;
		var d = lab.Cast(x, y, r.Base + 1, 0.6f, 0.8f, 0, 100, true); Assert.InRange(d, 1, 60); Assert.False(lab.Open(new((int)MathF.Floor(x + 0.6f * (d + 0.01f)), (int)MathF.Floor(y + 0.8f * (d + 0.01f)))));
	}
	[Fact] public void There_are_big_halls_and_every_way_up()
	{
		foreach (var (seed, _, lab) in Many())
		{
			Assert.True(lab.Rooms.Count(r => r.Hall) >= 4, $"seed {seed}"); foreach (var k in Enum.GetValues<WayKind>()) Assert.Contains(lab.Ways, w => w.Kind == k);
			foreach (var w in lab.Ways) Assert.InRange(w.High - w.Low, 2.9f, 4.1f); for (var y = 0; y < lab.Height; y++) for (var x = 0; x < lab.Width; x++) { var c = new Cell(x, y); if (lab.Open(c)) Assert.True(lab.Ceil(c) - lab.Floor(c) >= 2, $"seed {seed}: no headroom at {c}"); }
		}
	}
	[Fact] public void A_shot_stops_at_the_floor_and_flies_over_a_desk()
	{
		var lab = LabMaker.Make(3); var r = lab.Boss; float x = r.Middle.X + 0.5f, y = r.Middle.Y + 0.5f; Assert.InRange(lab.Cast(x, y, r.Base + 1.6f, 1, 0, -0.8f, 100, true), 1.99f, 2.01f);
		var g = lab.Gear.First(g => Gear.High(g.Kind) < 1 && lab.Walkable(g.At + new Cell(0, g.H)) && g.W > 1); float gx = g.At.X + 0.5f, gy = g.At.Y + g.H + 0.5f, z = lab.Floor(g.At); Assert.InRange(lab.Cast(gx, gy, z + 0.5f, 0, -1, 0, 1), 0.4f, 0.6f); Assert.Equal(1, lab.Cast(gx, gy, z + 1.6f, 0, -1, 0, 1), 3);
	}
}
