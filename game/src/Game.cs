using Godot;
using InsoHandS.Core;
namespace InsoHandS;

public enum Mode { Title, Play, Cards, Pause, Over }
public enum PickupKind { Sample, Health, Ammo, Shotgun, Arc, Axe }

/// <summary>
/// The conductor. There is one loop, `_Process`, and it calls everybody in a fixed order; nobody else has a `_Process` of their own.
/// Rules that concern several actors (shots, blasts, loot, levels) are here, what one actor does is in its own class.
/// </summary>
public partial class Game : Node
{
	public PixelView View = null!; public Hud Hud = null!; public LabWorld World = null!; public Lab Lab = null!; public Flow Flow = null!; public Hero Hero = null!; public Bits Bits = null!; public Boss? Boss;
	public Mode Mode = Mode.Title; public Rng Dice = new((ulong)DateTime.Now.Ticks); public ulong Seed; public int Depth = 1; public bool God;
	public readonly List<Actor> Actors = []; public readonly Dictionary<Cell, Actor> GearAt = []; public readonly List<Mutation> Offer = []; private readonly Dictionary<Mutation, int> _taken = [];
	/// <summary>health and damage of the enemies, by depth</summary>
	public float Tough => 1 + 0.28f * (Depth - 1); public float Mean => 1 + 0.18f * (Depth - 1);
	public string Task { get; private set; } = ""; public string Hint { get; private set; } = ""; public Vector2? Goal { get; private set; }
	/// <summary>a point above the floor</summary>
	public Vector3 On(Vector2 at, float up = 0) => new(at.X, Lab.Ground(at.X, at.Y) + up, at.Y);
	public Map Map = null!;

	private sealed class Pickup { public PickupKind Kind; public Node3D Node = null!; public Vector2 At, V; public float Age, Z; }
	private sealed class Shot { public Node3D Node = null!; public Vector2 At, V; public float Damage, Life = 4, Homing, Z, Climb; public Color C; }
	private sealed class Fade { public Node3D Node = null!; public float Life, Full; public Action<float>? Do; }
	private sealed class Cloud { public Vector2 At; public float Life, Tick; public FogMaterial Fog = null!; public Node3D Node = null!; }
	private readonly List<Pickup> _pickups = []; private readonly List<Shot> _shots = []; private readonly List<Fade> _fades = []; private readonly List<Cloud> _clouds = []; private readonly List<Puppet> _dead = []; private readonly List<(float At, Action Do)> _later = [];
	private Node3D _things = null!; private float _time, _freeze, _flow; private int _nests, _room = -1; private Vector2? _lift; private Intent _in; private Bot? _bot;

	public override void _Ready()
	{
		var args = OS.GetCmdlineUserArgs(); string? Arg(string n) { var i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
		Seed = ulong.TryParse(Arg("--seed"), out var s) ? s : Dice.Bits() % 100000; God = args.Contains("--god"); if (Arg("--seed") != null) Dice = new Rng(Seed); if (int.TryParse(Arg("--depth"), out var d)) Depth = d;
		View = new PixelView(); AddChild(View); Hud = new Hud { Game = this }; AddChild(Hud); AddChild(new Sfx()); Settings.Load(this); if (args.Contains("--top")) View.First = false; if (args.Contains("--deep")) { View.First = false; View.Deep = true; } Input.MouseMode = Input.MouseModeEnum.Hidden; Load();
		if (args.Contains("--boss")) { foreach (var n in Actors.OfType<Nest>().ToList()) n.Hurt(new Hit(9999, Vector2.Right)); Hero.At = Lab.Doors.Where(d => d.Room == Lab.Boss.Id).Select(d => new Vector2(d.Middle.X + 0.5f + d.Out.X * 2, d.Middle.Y + 0.5f + d.Out.Y * 2)).First(); Hero.Z = Lab.Ground(Hero.At.X, Hero.At.Y); Hero.Has[1] = Hero.Has[2] = true; Hero.Spare[1] = Hero.Spare[2] = 90; } // straight to the last room
		if (args.Contains("--gore")) { Hero.At = new(Lab.Start.Middle.X + 0.5f, Lab.Start.Y + 4.6f); View.Yaw = Mathf.Pi; for (var i = 0; i < 6; i++) { Foe f = i % 3 == 1 ? new DeepOne() : i % 3 == 2 ? new Cultist() : new Infected(); var heavy = i < 4; Spawn(f, new(Lab.Start.X + 1.5f + i * (Lab.Start.W - 3) / 5f, Lab.Start.Y + 2.2f), true); After(0.5f + i * 0.25f, () => f.Hurt(new Hit(500, new Vector2(0.1f, -1).Normalized(), heavy ? 9 : 4))); } } // for judging blood: six deaths at the north wall of the airlock
		if (args.Contains("--bot")) { _bot = new Bot(this, Arg("--shots"), float.Parse(Arg("--every") ?? "5", System.Globalization.CultureInfo.InvariantCulture), float.Parse(Arg("--time") ?? "60", System.Globalization.CultureInfo.InvariantCulture), args.Contains("--gore")); if (!args.Contains("--title")) Mode = args.Contains("--pause") ? Mode.Pause : Mode.Play; }
	}

	// ---- a level ------------------------------------------------------------------------------------------

	private void Load()
	{
		var hero = Hero; if (hero != null) _things.RemoveChild(hero); _things?.QueueFree(); World?.QueueFree(); Actors.Clear(); GearAt.Clear(); _pickups.Clear(); _shots.Clear(); _fades.Clear(); _clouds.Clear(); _dead.Clear(); _later.Clear(); Boss = null; _lift = null; _room = -1; _nests = 0;
		var rng = new Rng(Seed * 31 + (ulong)Depth); Lab = LabMaker.Make(Seed * 100 + (ulong)Depth, Depth); Flow = new Flow(Lab); World = LabWorld.Create(Lab, rng); View.World.AddChild(World); World.Inside = View.First; Map = new Map(Lab); _things = new Node3D { Name = "Things" }; View.World.AddChild(_things); _things.AddChild(Bits = new Bits { Game = this });
		foreach (var g in Lab.Gear) { Actor a = g.Alive ? new LivingGear { Gear = g, Kind = g.Kind, Home = Lab.RoomAt(g.At) } : new Furniture { Gear = g }; Enter(a, new(g.At.X + g.W / 2f, g.At.Y + g.H / 2f)); }
		foreach (var r in Lab.Rooms)
		{
			Vector2 Free() { for (var i = 0; i < 60; i++) { var c = new Cell(rng.Int(r.X + 1, r.X + r.W - 2), rng.Int(r.Y + 1, r.Y + r.H - 2)); if (Lab.Walkable(c)) return new(c.X + 0.5f, c.Y + 0.5f); } return new(r.Middle.X + 0.5f, r.Middle.Y + 0.5f); }
			if (r.Kind == RoomKind.Airlock) continue; var m = new Vector2(r.Middle.X + 0.5f, r.Middle.Y + 0.5f); if (r.Kind == RoomKind.PatientZero) { Enter((Seed + (ulong)Depth) % 2 == 0 ? new Dreamer { Home = r } : new PatientZero { Home = r }, m); Sigil(m, 6.2f, Eldritch.Mind); for (var i = 0; i < 3; i++) Enter(new Tentacle { Home = r }, Free()); for (var i = 0; i < 16; i++) { var side = i % 2 == 0; Weed(new(side ? rng.Range(r.X + 0.3f, r.X + r.W - 0.3f) : rng.Chance(0.5f) ? r.X + 0.25f : r.X + r.W - 0.25f, side ? r.Y + 0.25f : rng.Range(r.Y + 0.3f, r.Y + r.H - 0.3f)), rng.Range(0.9f, 2.3f)); } continue; }
			if (r.HasNest) { Enter(new Nest { Home = r }, m); _nests++; } for (var i = rng.Int(1, 2) + (Depth + r.Depth) / 5 + (r.Hall ? 2 : 0); i > 0; i--) Enter(rng.Chance(0.4f) ? new DeepOne { Home = r } : new Infected { Home = r }, Free());
			if (r.HasNest) { var idol = Actors.OfType<Nest>().Last(); for (var i = 0; i < 2; i++) { var p = m + Vector2.Right.Rotated(i * Mathf.Pi + 0.78f) * 2.7f; if (Lab.Walkable(new(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y)))) Enter(new Cultist { Home = r, Idol = idol }, p); } }
			else if (r.Depth + Depth >= 4 && rng.Chance(0.5f)) Enter(rng.Chance(0.5f) ? new StarSpawn { Home = r } : new Brute { Home = r }, Free()); if (r.Depth + Depth >= 3 && rng.Chance(0.4f)) Enter(new MindEater { Home = r }, Free());
			for (var i = r.HasNest ? 1 : rng.Chance(0.55f) ? rng.Int(1, 2) : 0; i > 0; i--) Enter(new Tentacle { Home = r }, Free());
		}
		Haunt(rng);
		if (hero == null) { Hero = new Hero(); } Hero.At = new(Lab.Start.Middle.X + 0.5f, Lab.Start.Middle.Y + 0.5f); Hero.Game = this; Hero.Z = Lab.Ground(Hero.At.X, Hero.At.Y); _things.AddChild(Hero); if (hero == null) Hero.Begin(); else Hero.Position = Hero.Foot;
		if (Depth == 1) { Drop(PickupKind.Shotgun, new(Hero.At.X + 2, Hero.At.Y)); }
		{ var d = Lab.Doors.First(d => d.Room == Lab.Start.Id); View.Yaw = Actor.Yaw(new Vector2(d.Middle.X + 0.5f, d.Middle.Y + 0.5f) - Hero.At); View.Tilt = 0; } View.Jump(On(Hero.At, 0.8f)); Look(0); if (Mode != Mode.Title) Hud.Banner($"SUBLEVEL {Depth}", "SOMETHING DREAMS DOWN HERE. WAKE IT BADLY."); Flow.Fill(Hero.Cell); Tasks();
	}
	/// <summary>corridors are not safe either: walkers, sleepers and tentacles, well apart, and none near the door one starts behind</summary>
	private void Haunt(Rng rng)
	{
		var spots = new List<Cell>(); for (var y = 1; y < Lab.Height - 1; y++) for (var x = 1; x < Lab.Width - 1; x++) { var c = new Cell(x, y); var free = true; for (var i = 0; i < 9 && free; i++) free = Lab.Hallway(new(x + i % 3 - 1, y + i / 3 - 1)); if (free) spots.Add(c); }
		rng.Shuffle(spots); var taken = new List<Cell>(); static float Gap(Cell a, Cell b) => new Vector2(a.X - b.X, a.Y - b.Y).Length();
		foreach (var c in spots)
		{
			if (taken.Count >= Math.Min(8 + Depth, 14)) break; if (Gap(c, Lab.Start.Middle) < 18 || taken.Any(t => Gap(t, c) < 13)) continue; taken.Add(c); var u = rng.Unit(); var at = new Vector2(c.X + 0.5f, c.Y + 0.5f);
			Enter(u < 0.45f ? new Infected { Roams = true } : u < 0.62f ? new Infected() : u < 0.8f ? new Tentacle() : Depth > 1 && u > 0.93f ? new MindEater() : new DeepOne(), at);
		}
	}
	private void Enter(Actor a, Vector2 at) { a.Game = this; a.At = at; a.Z = Lab.Ground(at.X, at.Y); Actors.Add(a); _things.AddChild(a); a.Begin(); }
	public void Spawn(Foe f, Vector2 at, bool awake) { var (x, y) = Lab.Push(at.X, at.Y, Lab.Ground(at.X, at.Y), 0.4f); f.Awake = awake; Enter(f, new(x, y)); Bits.Goo(On(new(x, y), 0.3f), Vector3.Up, 8); }
	public void Clear(Gear g) { foreach (var t in g.Tiles) { Lab.Block(t, false); GearAt.Remove(t); } }

	private void Tasks()
	{
		if (_lift is { } lift) { Task = "TAKE THE LIFT DOWN"; Goal = lift; }
		else if (_nests > 0) { Task = $"SILENCE THE NESTS: {_nests} LEFT"; Goal = Actors.OfType<Nest>().Where(n => !n.Dead).OrderBy(n => Flow.Steps(n.Cell)).ThenBy(n => n.At.DistanceSquaredTo(Hero.At)).FirstOrDefault()?.At; }
		else { var b = Actors.OfType<Boss>().FirstOrDefault(); Task = $"{b?.Title} IS UNLOCKED"; Goal = b?.At; }
	}
	public void NestDown(Vector2 at)
	{
		_nests--; if (!Hero.Has[2]) Drop(PickupKind.Arc, at); else if (!Hero.HasAxe) Drop(PickupKind.Axe, at); else Drop(PickupKind.Ammo, at); Drop(PickupKind.Health, at);
		if (_nests == 0) { World.Unlock(); Hud.Banner($"{Actors.OfType<Boss>().First().Room} IS OPEN", "THAT WAS A SAFETY FEATURE"); Sfx.Play("secured", 0, 0.8f); } else Hud.Banner("A NEST FALLS SILENT", $"{_nests} STILL SINGING");
	}
	public void Won(Boss boss)
	{
		var at = boss.At; 		Boss = null; for (var i = 0; i < 2; i++) Drop(PickupKind.Health, at); if (!Hero.HasAxe) Drop(PickupKind.Axe, at); foreach (var f in Actors.OfType<Foe>().Where(f => f.Awake && !f.Dead).ToList()) f.Hurt(new Hit(9999, (f.At - at).Normalized(), 6)); Hud.Banner($"{boss.Title} IS DEAD", boss.Epitaph);
		var c = Lab.Boss.Middle; _lift = new(c.X + 0.5f, c.Y + 0.5f); var k = new MeshKit(); k.Paint(new(0.3f, 0.33f, 0.36f), 0.3f, 0.8f).Tube(Vector3.Zero, 1.3f, 1.2f, 0.1f, 16); k.Paint(new(0.3f, 1f, 0.7f), 0.3f, 0, 3, 3).Tube(new(0, 0.1f, 0), 0.9f, 0.9f, 0.02f, 16); k.Paint(new(0.3f, 0.33f, 0.36f), 0.3f, 0.8f).Tube(new(0, 0.12f, 0), 0.75f, 0.75f, 0.02f, 16); var n = new MeshInstance3D { Mesh = k.Mesh(LabKit.Material), Position = On(_lift.Value) }; _things.AddChild(n); n.AddChild(new OmniLight3D { Position = new(0, 1, 0), LightColor = new(0.3f, 1f, 0.7f), LightEnergy = 3, OmniRange = 6, LightVolumetricFogEnergy = 4 }); Tasks();
	}
	public void Lost() { After(1.6f, () => Mode = Mode.Over); }
	public void Mutate()
	{
		Offer.Clear(); var deck = Mutation.All.Where(m => _taken.GetValueOrDefault(m) < m.Most).ToList(); Dice.Shuffle(deck); Offer.AddRange(deck.Take(3)); if (Offer.Count == 0) return; Mode = Mode.Cards; Sfx.Play("secured", -4, 1.2f);
	}
	private void Take(int i) { if (i < 0 || i >= Offer.Count) return; var m = Offer[i]; _taken[m] = _taken.GetValueOrDefault(m) + 1; m.Do(Hero); Mode = Mode.Play; Shock(Hero.At, 3.5f, 12); Hud.Banner(m.Name, m.Text); }

	// ---- the loop -----------------------------------------------------------------------------------------

	public override void _Process(double delta)
	{
		var dt = (float)Math.Min(delta, 0.05); if (_bot != null) _in = _bot.Think(dt); else Hands();
		if (Mode == Mode.Cards && _in.Pick > 0) { Take(_in.Pick - 1); _in = default; }
		if (Mode is Mode.Play or Mode.Over) { if (_freeze > 0) { _freeze -= dt; dt *= 0.06f; } Step(dt); }
		else if (Mode == Mode.Title) { World.Update(dt, Hero.At, Hero.Z, 0.3f, []); Hero.Puppet.Tick(dt); }
		Mouse(); Look((float)delta); Hud.Tick((float)delta); _in.Melee = _in.Dodge = _in.Reload = _in.Use = false; _in.Swap = _in.Pick = 0;
	}

	private void Step(float dt)
	{
		_time += dt; for (var i = _later.Count - 1; i >= 0; i--) if (_later[i].At <= _time) { var f = _later[i].Do; _later.RemoveAt(i); f(); }
		if ((_flow -= dt) < 0) { _flow = 0.15f; Flow.Fill(Hero.Cell); Tasks(); }
		Lifts(dt); Hero.Act(_in, dt); Map.See(Hero.At); foreach (var a in Actors.ToArray()) if (!a.Dead && a.At.DistanceSquaredTo(Hero.At) < 30 * 30) a.Tick(dt); Apart(); Actors.RemoveAll(a => a.Dead);
		Shots(dt); Pickups(dt); Clouds(dt); for (var i = _fades.Count - 1; i >= 0; i--) { var f = _fades[i]; f.Life -= dt; if (f.Life <= 0) { f.Node.QueueFree(); _fades.RemoveAt(i); } else f.Do?.Invoke(1 - f.Life / f.Full); }
		foreach (var p in _dead) if (!p.Done) p.Tick(dt); World.Update(dt, Hero.At, Hero.Z, Hero.Dread, Actors.OfType<Foe>().Where(f => f.Awake).Select(f => f.At)); if (Dice.Chance(dt * 14)) Bits.Mote(new(Hero.At.X + Dice.Range(-11, 11), Hero.Z + Dice.Range(0.2f, 2.4f), Hero.At.Y + Dice.Range(-7, 7)), new(0.2f, 0.9f, 0.7f)); Bits.Tick(dt); if (!Hero.Dead) Madness(dt);

		Hint = ""; if (_lift is { } l && Hero.At.DistanceTo(l) < 1.7f) { Hint = "E  GO DEEPER"; if (_in.Use) { Depth++; Hero.Hp = Mathf.Min(Hero.MaxHp, Hero.Hp + 40); Load(); return; } }
		var room = Lab.RoomAt(Hero.Cell); if (room != null && room.Id != _room) { _room = room.Id; if (Mode == Mode.Play && _time > 1) Hud.Banner(room.Kind == RoomKind.PatientZero ? Actors.OfType<Boss>().FirstOrDefault()?.Room ?? "SILENCE" : Fittings.Name(room.Kind), room.HasNest && Actors.OfType<Nest>().Any(n => n.Home == room) ? "SOMETHING GREW HERE" : ""); }
	}

	/// <summary>nobody stands in anybody else</summary>
	private void Apart()
	{
		var solid = Actors.Where(a => a.Solid && !a.Dead).Append(Hero).ToList();
		for (var i = 0; i < solid.Count; i++) for (var j = i + 1; j < solid.Count; j++)
			{
				Actor a = solid[i], b = solid[j]; if (Mathf.Abs(a.Z - b.Z) > 1.6f) continue; var d = b.At - a.At; var r = a.Radius + b.Radius; var l = d.LengthSquared(); if (l >= r * r || (b == Hero && Hero.Untouchable)) continue; l = Mathf.Sqrt(l); var n = l < 0.001f ? Vector2.Right : d / l; var share = a.Rooted ? 0 : b.Rooted ? 1 : a.Radius > b.Radius * 1.4f ? 0.15f : 0.5f; Nudge(a, -n * (r - l) * share); Nudge(b, n * (r - l) * (1 - share));
			}
	}
	private void Nudge(Actor a, Vector2 by) { if (by == Vector2.Zero) return; (a.At.X, a.At.Y) = Lab.Push(a.At.X + by.X, a.At.Y + by.Y, a.Z, a.Radius); a.Position = new(a.At.X, a.Position.Y, a.At.Y); }

	private float _whisper = 8, _ghost, _grab;
	/// <summary>
	/// Dread climbs where one should not be and fades elsewhere. Past half way there are visitors that are not real, and at the end
	/// something reaches up for the hero. It also makes him hit harder (Foe.Hurt), so staying mad is a choice.
	/// </summary>
	private void Madness(float dt)
	{
		var up = -0.015f; foreach (var f in Actors.OfType<Foe>()) if (!f.Dead && !f.Buried) up += f switch { Nest when f.At.DistanceTo(Hero.At) < 7 => 0.045f, MindEater { Awake: true } when f.At.DistanceTo(Hero.At) < 9 => 0.03f, InsoHandS.Boss { Awake: true } => 0.018f, _ => 0 };
		if (World.Stains.Get(Hero.At, 0) > 0.5f) up += 0.03f; foreach (var g in Actors.OfType<Furniture>()) if (g.Gear.Kind == GearKind.Idol && !g.Dead && g.At.DistanceTo(Hero.At) < 4.5f) up += 0.04f; Hero.Scare(Mathf.Min(up, 0.075f) * dt); View.Dread = Hero.Dread;
		float Near<T>(float r) where T : Foe => Actors.OfType<T>().Where(f => !f.Dead).Select(f => 1 - f.At.DistanceTo(Hero.At) / r).DefaultIfEmpty(0).Max(); Sfx.Mood("amb_lab", 0.8f, dt); Sfx.Mood("amb_dread", Hero.Dread * 1.3f, dt); Sfx.Mood("amb_nest", Near<Nest>(11), dt); Sfx.Mood("cultist_chant", Near<Cultist>(10), dt); if (Dice.Chance(dt / 25)) Sfx.Play("metal_groan", -14);
		if (Hero.Dread > 0.35f && (_whisper -= dt) < 0) { _whisper = Dice.Range(9, 16); Hud.Say(Hero.Chest + (View.First ? new Vector3(Hero.Aim.X * 4, Dice.Range(0, 0.8f), Hero.Aim.Y * 4) : Vector3.Zero) + new Vector3(Dice.Range(-2, 2), 0, Dice.Range(-2, 1)), Dice.Pick(Eldritch.Whispers), new(0.7f, 0.5f, 1f)); Sfx.Play("scream", -22, 0.3f); }
		if (Hero.Dread > 0.5f && (_ghost -= dt) < 0) { _ghost = Dice.Range(2.5f, 6) / (0.5f + Hero.Dread); Enter(new Phantom(), Hero.At + Vector2.Right.Rotated(Dice.Range(0, 6.28f)) * 7.5f); }
		if (Hero.Dread > 0.92f && (_grab -= dt) < 0) { _grab = 2.2f; Erupt(Hero.At, 0.75f, 12 * Mean); }
	}

	public void After(float t, Action f) => _later.Add((_time + t, f));
	public void Freeze(float t) => _freeze = Mathf.Max(_freeze, t);
	/// <summary>Wakes whoever hears it. Sound walks like feet do, round corners and through doors, so `steps` are tiles on the way.</summary>
	public void Noise(Vector2 at, int steps) { foreach (var f in Actors.OfType<Foe>()) if (!f.Awake && !f.Dead && f is not InsoHandS.Boss and not Tentacle && f.At.DistanceTo(at) < steps && Flow.Steps(f.Cell) <= steps) f.Wake(); }
	public IEnumerable<Actor> Around(Vector2 at, float r) => Actors.Where(a => !a.Dead && !a.Buried && a.At.DistanceTo(at) < r + a.Radius && Mathf.Abs(a.Z - Lab.Ground(at.X, at.Y)) < 2).ToList();
	private bool Reaches(Vector2 at, float r) => Hero.At.DistanceTo(at) < r && Mathf.Abs(Hero.Z - Lab.Ground(at.X, at.Y)) < 1.5f;

	// ---- hurting ------------------------------------------------------------------------------------------

	/// <summary>
	/// What a shot meets, and where. In first person the shot climbs by `slope` and has to pass by the body, with some goodwill;
	/// seen from above nobody can aim up or down, so there it hits whoever stands in line and can be seen.
	/// </summary>
	private Actor? Ray(Vector3 from, Vector2 dir, float slope, float range, out Vector3 end)
	{
		var at = new Vector2(from.X, from.Z); var far = Lab.Cast(at.X, at.Y, from.Y, dir.X, dir.Y, slope, range); Actor? hit = null; if (far < range) { var p = at + dir * (far + 0.02f); GearAt.TryGetValue(new(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y)), out hit); } var high = from.Y + slope * far;
		foreach (var a in Actors)
		{
			if (a.Dead || a.Buried || a is Furniture || a is LivingGear { Awake: false }) continue; var to = a.At - at; var along = to.Dot(dir); if (along < 0) continue; var off = (to - dir * along).LengthSquared(); var r = a.Radius + 0.12f; if (off > r * r) continue; var d = Mathf.Max(0, along - Mathf.Sqrt(r * r - off)); if (d > range) continue;
			if (View.First) { var h = from.Y + slope * d; if (d >= far || h < a.Z - 0.3f || h > a.Z + a.Tall + 0.3f) continue; high = h; }
			else if (Mathf.Abs(a.Z - Hero.Z) < 0.8f) { if (d >= far) continue; high = a.Chest.Y; }
			else { if (hit is Foe && d >= far || !Lab.Sees(at.X, at.Y, from.Y + 0.6f, a.At.X, a.At.Y, a.Chest.Y, false)) continue; high = a.Chest.Y; }
			far = d; hit = a;
		}
		end = new(at.X + dir.X * far, high, at.Y + dir.Y * far); return hit;
	}
	public void Bullet(Vector3 from, Vector3 muzzle, Vector2 dir, float slope, Gun gun, float damage)
	{
		var hit = Ray(from, dir, slope, gun.Range, out var end); var far = new Vector2(end.X - from.X, end.Z - from.Z).Length(); Beam(muzzle, end, new(1f, 0.8f, 0.45f), View.First ? 0.018f : 0.035f, 0.06f); if (hit != null) { var crit = Dice.Chance(0.08f); hit.Hurt(new Hit(damage * Dice.Range(0.85f, 1.15f) * (crit ? 2 : 1) * (gun.Pellets > 1 ? 1.25f - far / gun.Range * 0.7f : 1), dir, gun.Force, crit)); }
		if (far < gun.Range - 0.01f) Bits.Sparks(end - new Vector3(dir.X, 0, dir.Y) * 0.05f, new(-dir.X, 0.3f, -dir.Y), 4, new(1f, 0.75f, 0.35f), 5);
	}
	public void Arc(Vector3 eye, Vector3 from, Vector2 dir, float slope, Gun gun, float damage, int jumps)
	{
		var at = new Vector2(eye.X, eye.Z); bool Seen(Foe f) => Lab.Sees(at.X, at.Y, eye.Y, f.At.X, f.At.Y, f.Chest.Y, true); var next = Actors.OfType<Foe>().Where(f => f.Awake && !f.Dead && !f.Buried && f.At.DistanceTo(at) < gun.Range && Mathf.Abs((f.At - at).AngleTo(dir)) < 0.5f && Seen(f)).MinBy(f => f.At.DistanceTo(at) * (1 + Mathf.Abs((f.At - at).AngleTo(dir))));
		if (next == null) { var hit = Ray(eye, dir, slope, gun.Range, out var end); Bolt(from, end); hit?.Hurt(new Hit(damage, dir, 1)); Bits.Sparks(end, Vector3.Up, 6, new(0.5f, 0.75f, 1f)); return; }
		var done = new HashSet<Foe>(); var p = from; Foe? foe = next; for (var i = 0; i <= jumps && foe != null; i++) { Bolt(p, foe.Chest); p = foe.Chest; done.Add(foe); var here = foe; foe.Hurt(new Hit(damage * Mathf.Pow(0.85f, i), (here.At - at).Normalized(), 2)); Bits.Sparks(p, Vector3.Up, 6, new(0.5f, 0.75f, 1f)); Flash(p, new(0.45f, 0.65f, 1f), 2.5f, 4, 0.08f); foe = Actors.OfType<Foe>().Where(f => !f.Dead && f.Awake && !f.Buried && !done.Contains(f) && f.Off(here) < 4.2f && here.Eyes(f, true)).MinBy(f => f.Off(here)); }
	}
	/// <summary>hurts everything around, furniture too, so barrels set each other off</summary>
	public void Blast(Vector2 at, float r, float damage, bool byHero, float heroDamage = 24)
	{
		Sfx.Play("boom", -3, 1.25f); View.Shake(0.8f); World.Stains.Add(at, r * 0.8f, 2, 1); Flash(On(at, 1.2f), new(1f, 0.6f, 0.25f), 14, r * 3.4f, 0.3f); World.Marks.Floor("burn_mark", Dice.Int(0, 1), On(at), Vector2.One * r * 1.3f, Dice.Range(0, 6), false); Bits.Sparks(On(at, 0.6f), Vector3.Up, 50, new(1f, 0.55f, 0.15f), 11, 9, 0.12f); Smoke(at, r); Freeze(0.05f);
		foreach (var a in Around(at, r)) { var d = a.At - at; a.Hurt(new Hit(damage * (1.15f - 0.6f * d.Length() / (r + a.Radius)), d.Normalized(), 10, false, byHero)); } if (!byHero && Reaches(at, r)) Hero.Hurt(new Hit(heroDamage * Mean, (Hero.At - at).Normalized(), 12, ByHero: false));
	}
	/// <summary>a heavy blow of an enemy: hits the hero and breaks furniture</summary>
	public void Smash(Vector2 at, float r, float damage, Foe by) { if (Reaches(at, r + 0.1f)) Hero.Hurt(new Hit(damage, (Hero.At - by.At).Normalized(), 11, ByHero: false)); foreach (var a in Around(at, r).OfType<Furniture>()) a.Hurt(new Hit(80, (a.At - at).Normalized(), 0, ByHero: false)); }
	public void Trample(Vector2 at, float r) { foreach (var a in Around(at, r - 0.3f).OfType<Furniture>()) a.Hurt(new Hit(200, Vector2.Zero, 0, ByHero: false)); }
	public void Shock(Vector2 at, float r, float damage) { foreach (var a in Around(at, r).OfType<Foe>().Where(f => f.Awake)) { Bolt(On(at, 1), a.Chest); a.Hurt(new Hit(damage, (a.At - at).Normalized(), 9)); } Flash(On(at, 1), new(0.5f, 0.8f, 1f), 5, r * 2.5f, 0.15f); }
	/// <summary>something slow and glowing, aimed at the height of the hero's chest</summary>
	public void Shoot(Vector2 at, Vector2 v, float damage, Color c, float size, float homing = 0)
	{
		var z = Lab.Ground(at.X, at.Y) + 1; var climb = Mathf.Clamp((Hero.Z + 1 - z) / Mathf.Max(0.3f, at.DistanceTo(Hero.At) / v.Length()), -4, 4); var n = new MeshInstance3D { Mesh = Orb(c), Scale = Vector3.One * size * 2, Position = new(at.X, z, at.Y), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; _things.AddChild(n); if (_shots.Count < 22) n.AddChild(new OmniLight3D { LightColor = c, LightEnergy = 0.9f, OmniRange = 2.6f, LightVolumetricFogEnergy = 1.5f }); _shots.Add(new() { Node = n, At = at, V = v, Damage = damage, C = c, Homing = homing, Z = z, Climb = climb });
	}
	private void Shots(float dt)
	{
		for (var i = _shots.Count - 1; i >= 0; i--)
		{
			var s = _shots[i]; if (s.Homing > 0 && !Hero.Dead) s.V = s.V.Rotated(Mathf.Clamp(s.V.AngleTo(Hero.At - s.At), -s.Homing * dt, s.Homing * dt)); if (s.Homing > 0) s.Climb = Mathf.MoveToward(s.Climb, Mathf.Clamp((Hero.Z + 1 - s.Z) * 1.5f, -2, 2), dt * 4); s.At += s.V * dt; s.Z += s.Climb * dt; s.Life -= dt; s.Node.Position = new(s.At.X, s.Z, s.At.Y); var c = new Cell(Mathf.FloorToInt(s.At.X), Mathf.FloorToInt(s.At.Y)); var end = s.Life <= 0; if (!Lab.Open(c) || Lab.IsShut(c) || s.Z < Lab.Ground(s.At.X, s.At.Y) + 0.05f || s.Z > Lab.Ceil(c) || !Lab.Walkable(c) && GearAt.TryGetValue(c, out var o) && s.Z < o.Z + o.Tall) { end = true; if (GearAt.TryGetValue(c, out var g) && g is Furniture) g.Hurt(new Hit(6, s.V.Normalized(), 0, ByHero: false)); }
			if (!end && !Hero.Dead && Hero.At.DistanceTo(s.At) < Hero.Radius + 0.16f && s.Z > Hero.Z - 0.2f && s.Z < Hero.Z + 1.9f && !Hero.Untouchable) { Hero.Hurt(new Hit(s.Damage, s.V.Normalized(), 4, ByHero: false)); end = true; } if (!end) continue; Bits.Sparks(s.Node.Position, Vector3.Zero, 6, s.C, 4); s.Node.QueueFree(); _shots.RemoveAt(i);
		}
	}
	public void Gas(Vector2 at)
	{
		var fog = new FogMaterial { Density = 0, Albedo = new(0.2f, 0.9f, 0.6f), Emission = new(0f, 0.06f, 0.04f), EdgeFade = 0.6f }; var n = new FogVolume { Size = new(5.4f, 2.4f, 5.4f), Shape = RenderingServer.FogVolumeShape.Ellipsoid, Material = fog, Position = On(at, 0.6f) }; _things.AddChild(n); _clouds.Add(new() { At = at, Life = 7, Fog = fog, Node = n });
	}
	private void Clouds(float dt)
	{
		for (var i = _clouds.Count - 1; i >= 0; i--)
		{
			var c = _clouds[i]; c.Life -= dt; c.Fog.Density = Mathf.Min(1.1f, Mathf.Min((7 - c.Life) * 2, c.Life * 0.6f)); if (c.Life <= 0) { c.Node.QueueFree(); _clouds.RemoveAt(i); continue; }
			if ((c.Tick -= dt) > 0) continue; c.Tick = 0.5f; if (Reaches(c.At, 2.1f)) Hero.Hurt(new Hit(4, Vector2.Zero, 0, ByHero: false)); foreach (var f in Around(c.At, 2).OfType<Foe>().Where(f => f.Awake && f is not Nest)) f.Hurt(new Hit(7, Vector2.Zero, 0));
		}
	}
	private void Smoke(Vector2 at, float r) { var fog = new FogMaterial { Density = 1.4f, Albedo = new(0.35f, 0.32f, 0.3f), EdgeFade = 0.7f }; var n = new FogVolume { Size = Vector3.One * r * 1.6f, Material = fog, Position = On(at, 1), Shape = RenderingServer.FogVolumeShape.Ellipsoid }; Show(n, 1.6f, u => { fog.Density = 1.4f * (1 - u); n.Size = Vector3.One * r * (1.6f + u); n.Position = On(at, 1 + u); }); }

	// ---- light and lines ----------------------------------------------------------------------------------

	private void Show(Node3D n, float life, Action<float>? f = null) { _things.AddChild(n); _fades.Add(new() { Node = n, Life = life, Full = life, Do = f }); f?.Invoke(0); }
	public void Flash(Vector3 at, Color c, float energy, float range, float life) { var l = new OmniLight3D { Position = at, LightColor = c, OmniRange = range, LightVolumetricFogEnergy = 2, LightSpecular = 0.3f, ShadowEnabled = energy >= 5 }; Show(l, life, u => l.LightEnergy = energy * (1 - u)); }
	private static readonly Dictionary<Color, Material> Glows = []; private static readonly Dictionary<Color, Mesh> Orbs = []; private static readonly BoxMesh Cube = new() { Size = Vector3.One };
	private static Material Glow(Color c) { if (!Glows.TryGetValue(c, out var m)) Glows[c] = m = new StandardMaterial3D { AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 6, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled }; return m; }
	private static Mesh Orb(Color c) { if (!Orbs.TryGetValue(c, out var m)) Orbs[c] = m = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 4, Material = Glow(c) }; return m; }
	private void Beam(Vector3 a, Vector3 b, Color c, float thick, float life) { var d = b - a; if (d.LengthSquared() < 0.0025f) return; var n = new MeshInstance3D { Mesh = Cube, MaterialOverride = Glow(c), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(Basis.LookingAt(d, Mathf.Abs(d.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up) * Basis.FromScale(new(thick, thick, d.Length())), (a + b) / 2) }; Show(n, life); }
	public void Laser(Vector3 a, Vector3 b, float thick) => Beam(a, b, new(1f, 0.1f, 0.06f), thick, 0.02f);
	private void Bolt(Vector3 a, Vector3 b) { var p = a; var n = Math.Max(2, (int)(a.DistanceTo(b) * 2.2f)); for (var i = 1; i <= n; i++) { var q = a.Lerp(b, i / (float)n); if (i < n) q += new Vector3(Dice.Range(-0.28f, 0.28f), Dice.Range(-0.22f, 0.22f), Dice.Range(-0.28f, 0.28f)); Beam(p, q, new(0.45f, 0.7f, 1f), 0.05f, 0.09f); p = q; } }
	private static readonly Shader Ring = GD.Load<Shader>("res://shaders/ring.gdshader"), SlashShader = GD.Load<Shader>("res://shaders/slash.gdshader"); private static readonly ShaderMaterial RingMaterial = new() { Shader = Ring }, SlashMaterial = new() { Shader = SlashShader };
	public void Warn(Vector2 at, float r, float time, Actor? on = null) { var n = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * r * 2 }, MaterialOverride = RingMaterial, Position = On(at, 0.04f) }; Show(n, time, u => { n.SetInstanceShaderParameter("done", u); if (on is { Dead: false }) n.Position = On(on.At, 0.04f); }); }
	public void Slash(Hero h, float reach, float arc, bool mirrored)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int n = 14; for (var i = 0; i <= n; i++) { var u = i / (float)n; var a = Mathf.Lerp(-arc, arc, mirrored ? 1 - u : u); foreach (var (r, v) in ((float, float)[])[(reach * 0.45f, 0), (reach, 1)]) { st.SetUV(new(u, v)); st.AddVertex(new(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r)); } } for (var i = 0; i < n; i++) foreach (var k in (int[])[0, 1, 2, 1, 3, 2]) st.AddIndex(i * 2 + k);
		var m = new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = SlashMaterial, Position = h.Foot + Vector3.Up * 0.95f, Rotation = new(0.12f, Actor.Yaw(h.Aim), 0) }; Show(m, 0.2f, u => { m.SetInstanceShaderParameter("age", u); m.Position = h.Foot + Vector3.Up * 0.95f; });
	}
	private static readonly ShaderMaterial SigilMaterial = new() { Shader = GD.Load<Shader>("res://shaders/sigil.gdshader") };
	private MeshInstance3D Circle(Vector2 at, float r, Color c) { var n = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * r * 2 }, MaterialOverride = SigilMaterial, Position = On(at, 0.03f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; n.SetInstanceShaderParameter("size", r * 2); n.SetInstanceShaderParameter("tint", c); return n; }
	/// <summary>a rune circle that stays until somebody frees it</summary>
	public Node3D Sigil(Vector2 at, float r, Color c) { var n = Circle(at, r, c); _things.AddChild(n); return n; }
	public MeshInstance3D Weed(Vector2 at, float tall) { var n = Tentacles.Weed(On(at), tall, Dice); _things.AddChild(n); return n; }
	public void Shrivel(MeshInstance3D weed) { _fades.Add(new() { Node = weed, Life = 0.9f, Full = 0.9f, Do = u => weed.Scale = new(1, Mathf.Max(0.02f, 1 - u), 1) }); }
	/// <summary>what is left of a tentacle that lost</summary>
	public void Wither(Vector3 at, float thick, Vector3 bend, Vector3 tip) { var n = Tentacles.Create(at, thick, 0.5f); Show(n, 0.8f, u => { Tentacles.Pose(n, bend * (1 - u), tip * (1 - u)); n.SetInstanceShaderParameter("thick", thick * (1 - 0.7f * u)); }); }
	/// <summary>A circle appears, and after `delay` something comes up through it. Everybody with a degree in the wrong subject can do this.</summary>
	public void Erupt(Vector2 at, float delay, float damage, float r = 1.05f)
	{
		if (!Lab.Open(new(Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Y)))) return; var c = Circle(at, r, Eldritch.Wrath); Show(c, delay + 0.5f, u => c.SetInstanceShaderParameter("power", Mathf.Min(1, u * 3) * (u > 0.7f ? 2 : 1))); Warn(at, r, delay);
		After(delay, () =>
		{
			if (!Sfx.Play("tentacle_burst", -3)) Sfx.Play("goo", -4, 0.7f); View.Shake(0.22f); World.Marks.Floor("cracks", Dice.Int(0, 3), On(at), Vector2.One * r * 1.3f, Dice.Range(0, 6), false); Bits.Goo(On(at, 0.1f), Vector3.Up, 12); World.Stains.Add(at, r * 0.8f, 1, 0.6f); if (Reaches(at, r + 0.1f)) { Hero.Hurt(new Hit(damage, (Hero.At - at).Normalized(), 8, ByHero: false)); Hero.Scare(0.03f); }
			for (var i = 0; i < 3; i++) { var d = Vector2.Right.Rotated(Dice.Range(0, 6.28f)); var n = Tentacles.Create(On(at) + new Vector3(d.X, 0, d.Y) * r * 0.35f, Dice.Range(0.12f, 0.2f), 0.25f); var tall = Dice.Range(1.5f, 2.4f); Show(n, 0.75f, u => { var up = Mathf.Min(1, u * 6) * Mathf.Min(1, (1 - u) * 3.5f); Tentacles.Pose(n, new(d.X * 0.7f, tall * up, d.Y * 0.7f), new(d.X * -0.4f, tall * 1.15f * up - 0.2f, d.Y * -0.4f)); }); }
		});
	}
	/// <summary>for what does not leave a body: it sinks into itself</summary>
	public void Crumble(Actor a, Puppet p) { var t = p.GlobalTransform; a.RemoveChild(p); var full = p.Scale; var last = 0f; Show(p, 1.8f, u => { p.Tick((u - last) * 1.8f); last = u; p.Scale = new Vector3(full.X * (1 + 0.3f * u), full.Y * Mathf.Max(0.03f, 1 - u * u), full.Z * (1 + 0.3f * u)); }); p.GlobalTransform = t; a.QueueFree(); }
	/// <summary>the body stays where it fell; the oldest makes room</summary>
	public void Bury(Actor a, Puppet p) { foreach (var s in p.Skins) { s.SetInstanceShaderParameter("flash", 0f); s.SetInstanceShaderParameter("rim", Colors.Transparent); } var t = p.GlobalTransform; a.RemoveChild(p); _things.AddChild(p); p.GlobalTransform = t; _dead.Add(p); if (_dead.Count > 45) { _dead[0].QueueFree(); _dead.RemoveAt(0); } a.QueueFree(); }

	// ---- things to pick up --------------------------------------------------------------------------------

	public static Node3D Model(string weapon, float scale, Vector3 at, Vector3 turn) { var m = GD.Load<PackedScene>($"res://assets/weapons/{weapon}.glb").Instantiate<Node3D>(); m.Scale = Vector3.One * scale; m.Position = at; m.Rotation = turn; return m; }
	private static readonly Dictionary<PickupKind, Mesh> Loot = [];
	public void Drop(PickupKind kind, Vector2 at)
	{
		Node3D n; if (kind is PickupKind.Shotgun or PickupKind.Arc or PickupKind.Axe) { n = new Node3D(); n.AddChild(Model(kind.ToString().ToLowerInvariant(), 1.7f, new(0, 0.7f, 0), new(0, 0, 0.5f))); n.AddChild(new OmniLight3D { Position = new(0, 0.8f, 0), LightColor = new(1f, 0.8f, 0.35f), LightEnergy = 2.4f, OmniRange = 3.5f, LightVolumetricFogEnergy = 5 }); }
		else
		{
			if (!Loot.TryGetValue(kind, out var mesh)) { var k = new MeshKit(); switch (kind) { case PickupKind.Sample: k.Paint(Eldritch.Glow, 0.2f, 0, 3.5f, 3).Box(Vector3.Zero, Vector3.One * 0.13f, 0.03f); break; case PickupKind.Health: k.Paint(new(0.85f, 0.88f, 0.88f), 0.3f).Box(Vector3.Zero, new(0.46f, 0.26f, 0.32f), 0.04f); k.Paint(new(1f, 0.12f, 0.1f), 0.3f, 0, 2.5f).Box(new(0, 0.26f, 0), new(0.26f, 0.02f, 0.08f)).Box(new(0, 0.26f, 0), new(0.08f, 0.021f, 0.26f)); break; default: k.Paint(new(0.32f, 0.36f, 0.2f), 0.5f).Box(Vector3.Zero, new(0.42f, 0.24f, 0.28f), 0.03f); k.Paint(new(1f, 0.7f, 0.2f), 0.3f, 0.5f, 2).Box(new(0, 0.24f, 0), new(0.3f, 0.05f, 0.05f)).Box(new(0, 0.24f, 0.08f), new(0.3f, 0.05f, 0.05f)); break; } Loot[kind] = mesh = k.Mesh(LabKit.Material); }
			n = new MeshInstance3D { Mesh = mesh };
		}
		n.Position = On(at); _things.AddChild(n); _pickups.Add(new() { Kind = kind, Z = n.Position.Y, Node = n, At = at, V = Vector2.Right.Rotated(Dice.Range(0, 6.28f)) * (kind is PickupKind.Shotgun ? 0 : Dice.Range(1.5f, 4.5f)) });
	}
	private void Pickups(float dt)
	{
		for (var i = _pickups.Count - 1; i >= 0; i--)
		{
			var p = _pickups[i]; p.Age += dt; p.V *= Mathf.Exp(-4 * dt); var to = Hero.At - p.At; var d = to.Length(); var wants = p.Kind switch { PickupKind.Sample => true, PickupKind.Health => Hero.Hp < Hero.MaxHp, _ => true };
			if (p.Age > 0.45f && wants && !Hero.Dead && d < (p.Kind == PickupKind.Sample ? 4.5f : 1.7f)) p.V = to / Mathf.Max(d, 0.01f) * Mathf.Min(13, 5 + p.Age * 5); var q = p.At + p.V * dt; var (x, y) = Lab.Push(q.X, q.Y, p.Z, 0.12f); p.At = new(x, y); p.Z = Mathf.MoveToward(p.Z, Lab.Ground(x, y), 7 * dt); p.Node.Position = new(x, p.Z + (p.Kind == PickupKind.Sample ? 0.25f + Mathf.Sin(p.Age * 5 + i) * 0.08f : 0.03f), y); p.Node.Rotation = new(0, Actor.Snap(p.Age * 1.6f), 0);
			if (d > 0.62f || p.Age < 0.3f || !wants || Hero.Dead) continue; p.Node.QueueFree(); _pickups.RemoveAt(i);
			switch (p.Kind)
			{
				case PickupKind.Sample: Sfx.Play("blip", -13, 1 + Hero.Xp * 0.02f); Hero.Gain(1); break;
				case PickupKind.Health: Hero.Hp = Mathf.Min(Hero.MaxHp, Hero.Hp + 30); Hud.Say(Hero.Chest, "+30", new(0.4f, 1f, 0.5f)); Sfx.Play("blip", -3, 0.7f); break;
				case PickupKind.Ammo: Hero.Spare[0] += 8; if (Hero.Has[1]) Hero.Spare[1] += 3; if (Hero.Has[2]) Hero.Spare[2] += 4; Hud.Say(Hero.Chest, "AMMO", new(1f, 0.8f, 0.3f)); Sfx.Play("clank", -10, 1.5f); break;
				case PickupKind.Axe: Hero.HasAxe = true; Found("FIRE AXE", "WIDER, HARDER, REDDER"); break;
				case var k: var g = k == PickupKind.Shotgun ? 1 : 2; Hero.Has[g] = true; Hero.Weapon = g; Hero.Spare[g] += Hero.Guns[g].Magazine * 2; Found(Hero.Guns[g].Name, g == 1 ? "CROWD CONTROL" : "NOT CERTIFIED FOR INDOOR USE"); break;
			}
		}
	}
	private void Found(string what, string line) { Hud.Banner(what, line); Sfx.Play("secured", -2); Flash(Hero.Chest, new(1f, 0.8f, 0.4f), 4, 6, 0.4f); }

	// ---- lifts --------------------------------------------------------------------------------------------

	private readonly Dictionary<Lift, (float Goal, bool Ridden, float Wait)> _shafts = [];
	/// <summary>A lift leaves shortly after somebody steps on it, and an empty one comes to whoever waits at an end. The hero goes first.</summary>
	private void Lifts(float dt)
	{
		foreach (var l in Lab.Lifts)
		{
			var s = _shafts.TryGetValue(l, out var old) ? old : (Goal: l.Height, Ridden: false, Wait: 0f); var who = Actors.OfType<Foe>().Where(f => f.Awake && !f.Dead && !f.Buried).Append<Actor>(Hero).Where(a => !a.Dead && a.At.DistanceTo(Middle(l)) < 7).ToList(); var riders = who.Where(a => l.Holds(a.Cell) && Mathf.Abs(a.Z - l.Height) < 0.5f).ToList(); var ridden = riders.Count > 0;
			if (ridden && !s.Ridden) s.Wait = 0.55f; if (ridden && l.Height == s.Goal && riders.Contains(Hero) && _in.Use) s.Wait = 0.01f;
			if (s.Wait > 0 && ridden && (s.Wait -= dt) <= 0) { s.Goal = l.Height < (l.Low + l.High) / 2 ? l.High : l.Low; if (Near(l)) _ = Sfx.Play("metal_groan", -10) || Sfx.Play("clank", -8, 0.5f); }
			if (!ridden && who.OrderBy(a => a == Hero ? 0 : 1).FirstOrDefault(a => a.At.DistanceTo(Middle(l)) < 5) is { } waits) s.Goal = Mathf.Abs(waits.Z - l.Low) < Mathf.Abs(waits.Z - l.High) ? l.Low : l.High;
			var was = l.Height; l.Height = Mathf.MoveToward(l.Height, s.Goal, dt * 1.6f); foreach (var a in riders) a.Z += l.Height - was; if (was != l.Height && l.Height == s.Goal && Near(l)) Sfx.Play("clank", -10, 0.7f); s.Ridden = ridden; _shafts[l] = s;
		}
		static Vector2 Middle(Lift l) => new(l.Middle.X + 0.5f, l.Middle.Y + 0.5f); bool Near(Lift l) => Hero.At.DistanceTo(Middle(l)) < 9;
	}

	// ---- camera, keyboard and mouse -----------------------------------------------------------------------

	private void Look(float dt)
	{
		if (View.First) { View.Stand(Hero, dt, _bot != null ? _in.Slope : null); return; }
		var look = Hero.At + (Hero.Dead || Mode != Mode.Play ? Vector2.Zero : (_in.Aim - Hero.At).LimitLength(9) * 0.28f); View.Follow(new(look.X, Hero.Z + 0.8f, look.Y), dt);
	}
	public void Switch() { View.First = !View.First; World.Inside = View.First; if (View.First) View.Yaw = Actor.Yaw(Hero.Aim); else View.Jump(On(Hero.At, 0.8f)); Settings.Save(this); }
	/// <summary>In first person the mouse belongs to the game while playing. Never when the bot plays: somebody may be using that mouse.</summary>
	private void Mouse() { var want = View.First && Mode == Mode.Play && _bot == null && GetWindow().HasFocus() ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Hidden; if (Input.MouseMode != want) Input.MouseMode = want; }

	private void Hands()
	{
		static float K(Key a, Key b) => (Input.IsPhysicalKeyPressed(b) ? 1 : 0) - (Input.IsPhysicalKeyPressed(a) ? 1 : 0);
		var walk = new Vector2(K(Key.A, Key.D), K(Key.W, Key.S)); _in.Run = Input.IsPhysicalKeyPressed(Key.Shift); _in.Shoot = Input.IsMouseButtonPressed(MouseButton.Right); _in.Melee |= Input.IsMouseButtonPressed(MouseButton.Left);
		if (!View.First) { _in.Move = walk; _in.Aim = View.ToWorld(GetViewport().GetMousePosition(), Hero.Z + 1); return; }
		var ahead = Actor.Dir(View.Yaw); _in.Move = ahead * -walk.Y + new Vector2(-ahead.Y, ahead.X) * walk.X; _in.Aim = Hero.At + ahead * 4; _in.Slope = Mathf.Tan(View.Tilt);
	}
	public override void _Input(InputEvent e)
	{
		if (_bot != null) return; // somebody else may be typing
		if (e is InputEventMouseMotion m) { if (Input.MouseMode == Input.MouseModeEnum.Captured) View.Turn(m.Relative); else if (Mode == Mode.Pause && (m.ButtonMask & MouseButtonMask.Left) != 0) Hud.Menu(m.Position / View.Zoom, true); return; }
		if (e is InputEventMouseButton { Pressed: true } b)
		{
			if (Mode == Mode.Title) { Mode = Mode.Play; Hud.Banner("SUBLEVEL 1", "SOMETHING DREAMS DOWN HERE. WAKE IT BADLY."); } else if (Mode == Mode.Pause && b.ButtonIndex == MouseButton.Left) Hud.Menu(b.Position / View.Zoom, false); else if (Mode == Mode.Cards && b.ButtonIndex == MouseButton.Left) { for (var i = 0; i < Offer.Count; i++) if (Hud.CardAt(i).HasPoint(b.Position / View.Zoom)) _in.Pick = i + 1; }
			if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) _in.Swap = -1;
		}
		if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
		switch (k.PhysicalKeycode)
		{
			case Key.Space: _in.Dodge = true; break; case Key.R: if (Mode == Mode.Over) Again(); else _in.Reload = true; break; case Key.E: _in.Use = true; break;
			case Key.Key1 or Key.Key2 or Key.Key3: var n = (int)(k.PhysicalKeycode - Key.Key1) + 1; if (Mode == Mode.Cards) _in.Pick = n; else _in.Swap = n; break;
			case Key.Escape: if (Mode is Mode.Play or Mode.Pause) Mode = Mode == Mode.Pause ? Mode.Play : Mode.Pause; else if (Mode == Mode.Title) GetTree().Quit(); break; case Key.Q: if (Mode is Mode.Pause) GetTree().Quit(); break;
			case Key.Minus or Key.KpSubtract: Loud(Sfx.Volume - 1); break; case Key.Equal or Key.KpAdd: Loud(Sfx.Volume + 1); break; case Key.M: Hud.BigMap = !Hud.BigMap; break;
			case Key.Bracketleft: Quick(-1); break; case Key.Bracketright: Quick(1); break; case Key.V: Switch(); break; case Key.P: Bend(); break;
			case Key.F: Hero.Torch = !Hero.Torch; if (!Sfx.Play("torch_click", -4)) Sfx.Play("blip", -12, 0.6f); break;
			case Key.F2: View.Retro = !View.Retro; break; case Key.F11: Full(); break;
		}
	}
	/// <summary>the view from above, flat or with depth</summary>
	public void Bend() { View.Deep = !View.Deep; if (!View.First) Hud.Banner(View.Deep ? "PERSPECTIVE" : "ORTHOGRAPHIC"); Settings.Save(this); }
	public void Full() { var w = GetWindow(); w.Mode = w.Mode == Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen; Settings.Save(this); }
	private void Loud(int v) { Sfx.Loud(v); Hud.Banner($"VOLUME {Sfx.Volume}"); Settings.Save(this); }
	private void Quick(int by) { View.Speed = Math.Clamp(View.Speed + by, 1, 20); Hud.Banner($"MOUSE SPEED {View.Speed}"); Settings.Save(this); }
	private void Again() { Seed = Dice.Bits() % 100000; Depth = 1; _taken.Clear(); _things.RemoveChild(Hero); Hero.QueueFree(); Hero = null!; Mode = Mode.Play; Load(); }
}

/// <summary>What the player chose, kept in user://settings.cfg. The volume is only kept by released builds; from the editor the game always starts quiet.</summary>
public static class Settings
{
	private const string File = "user://settings.cfg"; private static bool Released => OS.HasFeature("template"); private static bool Bot => OS.GetCmdlineUserArgs().Contains("--bot");
	public static void Load(Game g)
	{
		var c = new ConfigFile(); if (Bot || c.Load(File) != Error.Ok) return; g.View.First = (bool)c.GetValue("view", "first", true); g.View.Deep = (bool)c.GetValue("view", "deep", false); g.View.Speed = Math.Clamp((int)c.GetValue("view", "speed", 8), 1, 20);
		if (!Released) return; Sfx.Loud((int)c.GetValue("sound", "volume", Sfx.Volume)); if ((bool)c.GetValue("view", "full", false)) g.GetWindow().Mode = Window.ModeEnum.Fullscreen;
	}
	public static void Save(Game g) { if (Bot) return; var c = new ConfigFile(); c.Load(File); c.SetValue("view", "first", g.View.First); c.SetValue("view", "speed", g.View.Speed); c.SetValue("view", "deep", g.View.Deep); if (Released) { c.SetValue("sound", "volume", Sfx.Volume); c.SetValue("view", "full", g.GetWindow().Mode == Window.ModeEnum.Fullscreen); } c.Save(File); }
}
