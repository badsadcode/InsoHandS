using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>
/// Plays the game for tests and takes pictures: `-- --bot --seed 7 --time 60 --shots D:/somewhere --every 5` (and `--god`, `--depth 3`, `--boss`, `--gore` for six deaths to look at, `--title` to begin with the title, `--top` or `--deep` for the view from above, `--pause` to look at the menu).
/// Not clever. It goes to the goal, hits what is near and shoots what is far.
/// </summary>
public sealed class Bot(Game game, string? shots, float every, float time, bool still = false)
{
	private Lab _lab = game.Lab; private Flow _flow = new(game.Lab); private float _t, _next = Math.Min(1.5f, every), _cards, _refill, _stuck, _worst, _sum, _loud = -200; private int _n, _frames; private Vector2 _last;
	public Intent Think(float dt)
	{
		_t += dt; _loud = Mathf.Max(_loud, AudioServer.GetBusPeakVolumeLeftDb(0, 0)); var real = (float)game.GetProcessDeltaTime(); if (_t > 2) { _worst = Mathf.Max(_worst, real); _sum += real; _frames++; }
		if (shots != null && _t >= _next) { _next += every; Snap(); } if (_t > time) { GD.Print($"BOT end: depth {game.Depth} kills {game.Hero.Kills} level {game.Hero.Level} hp {game.Hero.Hp:0} dead {game.Hero.Dead} task '{game.Task}' frame {_sum / Math.Max(1, _frames) * 1000:0.0} ms, worst {_worst * 1000:0} ms, volume {Sfx.Volume}, loudest {_loud:0} dB"); game.GetTree().Quit(); }
		if (game.Mode == Mode.Title && _t > 2) game.Mode = Mode.Play; if (game.Mode == Mode.Cards) { var first = _cards == 0; _cards += dt; if (first || _cards < 0.3f) return default; if (shots != null && _cards < 1) { _cards = 1; Snap(); return default; } return new() { Pick = 1 }; } _cards = 0; var h = game.Hero; var i = new Intent { Aim = h.At + h.Aim * 4, Slope = 0 }; if (_lab != game.Lab) { _lab = game.Lab; _flow = new Flow(_lab); }
		if (still) return new() { Aim = new(h.At.X, h.At.Y - 5), Slope = -0.12f };
		var foe = game.Actors.OfType<Foe>().Where(f => f.Awake && !f.Dead && !f.Buried && h.Eyes(f)).MinBy(f => f.At.DistanceTo(h.At) - f.Radius); var goal = game.Goal ?? h.At;
		if ((_refill -= dt) < 0) { _refill = 0.4f; _flow.Fill(new(Mathf.FloorToInt(goal.X), Mathf.FloorToInt(goal.Y)), 9999, false); _stuck = h.At.DistanceTo(_last) < 0.3f ? _stuck + 0.4f : 0; _last = h.At; }
		var n = _flow.Next(h.Cell); if (Math.Abs(n.X - h.Cell.X) <= 1 && game.Lab.LadderAt(h.Cell) is { } up && n == h.Cell + up) i.Slope = 0.5f; i.Move = (new Vector2(n.X + 0.5f, n.Y + 0.5f) - h.At).LimitLength(1) * 2; i.Use = true; i.Run = foe == null && game.Dice.Chance(0.25f); if (i.Move.LengthSquared() > 0.05f) i.Aim = h.At + h.Aim.Lerp(i.Move.Normalized(), 0.12f) * 4;
		if (foe != null && foe.At.DistanceTo(h.At) < 10)
		{
			i.Aim = foe.At; i.Slope = (foe.Chest.Y - h.Eye.Y) / Mathf.Max(0.5f, foe.At.DistanceTo(h.At)); var d = foe.At.DistanceTo(h.At) - foe.Radius; i.Shoot = d > 1.6f; i.Melee = d < 1.7f; if (d < 6) i.Move = d < 1.2f ? Vector2.Zero : (h.At - foe.At).Normalized().Orthogonal() + (foe.At - h.At).Normalized() * (d > 3.5f || h.Loaded.Sum() + h.Spare.Sum() == 0 ? 1.4f : 0); if (game.Dice.Chance(dt * 0.8f)) i.Dodge = true;
			i.Swap = d > 1.6f && h.Has[2] && h.Loaded[2] + h.Spare[2] > 0 ? 3 : h.Has[1] && h.Loaded[1] + h.Spare[1] > 0 ? 2 : 1;
		}
		else if (_stuck > 1) { i.Melee = true; i.Move = i.Move.Rotated(game.Dice.Range(-1.2f, 1.2f)); }
		return i;
	}
	private void Snap()
	{
		System.IO.Directory.CreateDirectory(shots!); var file = $"{shots}/{_n++:00}.png"; var im = game.GetViewport().GetTexture().GetImage(); im.SavePng(file); GD.Print($"BOT {_t:0.0}s {file} at {game.Hero.At} z {game.Hero.Z:0.0} hp {game.Hero.Hp:0} dread {game.Hero.Dread:0.00} foes {string.Join(',', game.Actors.OfType<Foe>().Where(f => f.Awake).GroupBy(f => f.GetType().Name).Select(g => g.Key + g.Count()))} kills {game.Hero.Kills} nests '{game.Task}'");
	}
}
