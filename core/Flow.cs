namespace InsoHandS.Core;

/// <summary>Steps to the hero from every tile. Filled once for everybody, so a crowd finds its way for the price of one. Ways up count like any other tile, jumping down is allowed.</summary>
public sealed class Flow(Lab lab)
{
	private readonly int[] _steps = new int[lab.Width * lab.Height];
	private readonly Queue<Cell> _todo = new();
	public const int Never = int.MaxValue;
	public int Steps(Cell c) => lab.Inside(c) ? _steps[lab.Index(c)] : Never;

	public void Fill(Cell goal, int reach = 70, bool drop = true)
	{
		Array.Fill(_steps, Never); _todo.Clear(); if (!lab.Inside(goal)) return;
		_steps[lab.Index(goal)] = 0; _todo.Enqueue(goal);
		while (_todo.TryDequeue(out var c))
		{
			var s = _steps[lab.Index(c)] + 1; if (s > reach) continue;
			foreach (var d in Cell.Sides) { var n = c + d; if (lab.Walkable(n) && _steps[lab.Index(n)] == Never && lab.Step(n, c, drop)) { _steps[lab.Index(n)] = s; _todo.Enqueue(n); } }
		}
	}

	/// <summary>The neighbour that is nearest to the goal, corners included where both sides are free. The tile itself when there is no way.</summary>
	public Cell Next(Cell c)
	{
		var best = c; var least = Steps(c);
		for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++)
			{
				var n = c + new Cell(x, y); if (!lab.Walkable(n) || Steps(n) >= least) continue;
				if (x == 0 || y == 0) { if (!lab.Step(c, n)) continue; }
				else { Cell a = c + new Cell(x, 0), b = c + new Cell(0, y); if (!(lab.Step(c, a) && lab.Step(a, n) && lab.Step(c, b) && lab.Step(b, n))) continue; }
				least = Steps(n); best = n;
			}
		return best;
	}
}
