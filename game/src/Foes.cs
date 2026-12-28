using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>Something that hates the hero. Sleeps until it notices, then finds its way by the flow field that all of them share.</summary>
public abstract partial class Foe : Actor
{
	/// <summary>red blood inside, or something else</summary>
	protected virtual bool Red => false;
	public bool Awake; public int Worth = 1; public float Speed = 3, Power = 1; public Room? Home; protected float Clock, Venom; private float _venomTick;
	protected Hero Hero => Game.Hero; protected float Far => Off(Hero); protected Vector2 Toward => At.DistanceTo(Hero.At) < 0.01f ? Vector2.Down : (Hero.At - At).Normalized();
	protected float Face;
	protected void Skin(IEnumerable<GeometryInstance3D> s) => Skins.AddRange(s);

	public override void Tick(float dt)
	{
		base.Tick(dt); Clock += dt;
		if (!Awake) { if (!Hero.Dead && Far < Sight * (Hero.Torch ? 1 : 0.5f) && (Home == null || Home.Holds(Hero.Cell) || Far < 3) && Eyes(Hero, this is LivingGear)) Wake(); }
		if (Venom > 0 && (_venomTick -= dt) <= 0) { _venomTick = 0.5f; Venom -= 0.5f; Hurt(new Hit(5 * Hero.Traits.Venom, Vector2.Zero)); }
	}
	protected virtual float Sight => 5.5f;
	public void Wake() { if (Awake) return; Awake = true; Clock = 0; Woken(); }
	protected virtual void Woken() { }

	/// <summary>straight at the hero if nothing is in between, else along the flow field</summary>
	protected Vector2 Way()
	{
		if (Far < 12 && Clear(Hero.At)) return Toward; var n = Game.Flow.Next(Cell); if (n == Cell) return Far < 3 ? Toward : Vector2.Zero; return (new Vector2(n.X + 0.5f, n.Y + 0.5f) - At).Normalized();
	}
	protected bool Clear(Vector2 to) { var side = (to - At).Normalized().Orthogonal() * Radius * 0.9f; return Game.Lab.Walks(At.X + side.X, At.Y + side.Y, to.X, to.Y) && Game.Lab.Walks(At.X - side.X, At.Y - side.Y, to.X, to.Y); }
	protected void Turn(Vector2 to, float dt, float quick = 9) { if (to.LengthSquared() > 0.001f) Face = Mathf.LerpAngle(Face, Yaw(to), 1 - Mathf.Exp(-quick * dt)); }

	public override void Hurt(Hit h)
	{
		if (Dead) return; if (h.ByHero) h = h with { Damage = h.Damage * (1 + 0.35f * Hero.Dread) }; if (h.ByHero && Hero.Traits.Venom > 0 && h.Dir != Vector2.Zero) Venom = 3; base.Hurt(h); if (h.Dir != Vector2.Zero || h.Damage > 6) Game.Hud.Say(Chest, $"{h.Damage:0}", h.Crit ? new(1, 0.85f, 0.2f) : new(1, 1, 1), h.Crit);
		Game.Bits.Goo(Chest, new(h.Dir.X, 0.2f, h.Dir.Y), h.Melee ? 13 : 7, Red); if (h.Damage > 20 && Game.Dice.Chance(0.6f)) Splash(h, 0.16f, 0.32f); if (!Dead) { if (!Awake) Wake(); foreach (var f in Game.Actors.OfType<Foe>()) if (!f.Awake && f.At.DistanceTo(At) < 4) f.Wake(); }
	}
	private void Splash(Hit h, float small, float big) { if (h.Dir != Vector2.Zero) Game.World.Splats.Throw(At, h.Dir.Rotated(Game.Dice.Range(-0.35f, 0.35f)), Z + Tall * Game.Dice.Range(0.45f, 0.9f), Game.Dice.Range(small, big), Red, 3.6f); }
	/// <summary>Hit hard enough (shotgun, last blow of a combo, explosion, a lucky shot), nothing is left to bury.</summary>
	protected bool Burst(Hit h)
	{
		if (h.Force < 7 && !h.Crit) return false; var way = new Vector3(h.Dir.X, 0, h.Dir.Y); Game.Bits.Gibs(Chest, way, 20, Red); Game.Bits.Goo(Chest, way, 34, Red); for (var i = 0; i < 4; i++) Splash(h, 0.3f, 0.62f); Game.World.Stains.Add(At, 1.3f, Red ? 3 : 1, 1); Sfx.Play("goo", 2, 0.75f); Game.View.Shake(0.3f); Game.Freeze(0.05f); QueueFree(); return true;
	}
	protected override void Die(Hit h)
	{
		var wet = Red ? 3 : 1; var pool = At + h.Dir * 0.4f; for (var i = 1; i < 6; i++) { var d = i; Game.World.Stains.Add(At + h.Dir.Rotated(Game.Dice.Range(-0.3f, 0.3f)) * d * 0.42f, 0.42f - d * 0.05f, wet, 0.9f); Game.After(i * 0.7f, () => Game.World.Stains.Add(pool, 0.35f + Radius * 0.5f + d * 0.11f, wet, 0.4f)); } Splash(h, 0.25f, 0.5f); Splash(h, 0.15f, 0.35f);
		Hero.Kills++; Hero.Scare(-0.012f); Game.Bits.Goo(Chest, new(h.Dir.X, 0.5f, h.Dir.Y), 26, Red); Sfx.Play("goo", 0); for (var i = 0; i < Worth; i++) Game.Drop(PickupKind.Sample, At);
		var luck = Game.Dice.Unit() / Hero.Traits.Loot; if (luck < 0.07f) Game.Drop(PickupKind.Health, At); else if (luck < 0.27f) Game.Drop(PickupKind.Ammo, At);
		if (Hero.Traits.Volatile > 0 && Game.Dice.Chance(Hero.Traits.Volatile)) Game.After(0.15f, () => Game.Blast(At, 2.2f, 40, true));
	}
}

/// <summary>Staff. Used to complain about the coffee.</summary>
public partial class Infected : Foe
{
	protected override bool Red => true;
	private Puppet _p = null!; private enum S { Sleep, Rise, Chase, Claw, Reel } private S _s; private float _t; private bool _hit; private string _run = "zombie_walk";
	/// <summary>walks up and down the corridors instead of sleeping, until it notices somebody</summary>
	public bool Roams; private Cell _beat; private Cell? _goal; private float _pause; protected override float Sight => Roams ? 9 : base.Sight;
	public override void Begin()
	{
		MaxHp = Hp = 46 * Game.Tough; Radius = 0.33f; Worth = 2; Face = Game.Dice.Range(0, 6.2f); Speed = Game.Dice.Chance(0.2f) ? 3.7f : Game.Dice.Range(1.3f, 1.9f); if (Speed > 3) _run = "zombie_run"; // one in five has not heard that this is the slow kind
		_p = Puppet.Create($"res://assets/characters/{(Game.Dice.Chance(0.6f) ? "infected_coat/infected_coat" : "infected_tech/infected_tech")}.glb", new(0.2f, 1f, 0.65f, 0.5f)); AddChild(_p); Skin(_p.Skins); _p.Play(Awake ? _run : Roams ? "idle_zombie" : "zombie_dormant"); if (Awake) _s = S.Chase; Position = Foot;
	}
	protected override void Woken() { _t = 0; if (Roams) _s = S.Chase; else { _s = S.Rise; _p.Play("zombie_rise", 1.7f, false); } if (!Sfx.Play("infected_moan", -4)) Sfx.Play("scream_short", -13, 0.8f); }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; var v = Vector2.Zero;
		switch (_s)
		{
			case S.Sleep: if (Roams) v = Stroll(dt); break;
			case S.Rise: Turn(Toward, dt, 4); if (_p.Done) _s = S.Chase; break;
			case S.Chase:
				if (Hero.Dead) { _p.Play("idle_zombie"); break; } var w = Way(); v = w * Speed; Turn(w, dt); _p.Play(v == Vector2.Zero ? "idle_zombie" : _run, Speed / (_run == "zombie_run" ? 3.2f : 1.1f));
				if (Far < 1.25f) { _s = S.Claw; _t = 0; _hit = false; _p.Play("claw", 1f, false, true); if (Game.Dice.Chance(0.3f)) _ = Sfx.Play("infected_attack", -4) || Sfx.Play("screech", -14, 1.3f); } break;
			case S.Claw:
				if (_p.Part < 0.45f) { Turn(Toward, dt, 6); v = Toward * 1.6f; }
				if (!_hit && _p.Part >= 0.5f) { _hit = true; if (Far < 1.5f && Mathf.Abs(Dir(Face).AngleTo(Toward)) < 1.1f) Hero.Hurt(new Hit(16 * Game.Mean, Toward, 5, ByHero: false)); }
				if (_p.Done) _s = S.Chase; break;
			case S.Reel: if (_t > 0.32f) _s = S.Chase; break;
		}
		Move(v, dt); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	/// <summary>straight on along the corridor, a while of staring at nothing, then on, or back if there is no other way</summary>
	private Vector2 Stroll(float dt)
	{
		if ((_pause -= dt) > 0) { _p.Play("idle_zombie"); return Vector2.Zero; }
		if (_goal is { } g) { var to = new Vector2(g.X + 0.5f, g.Y + 0.5f) - At; if (to.Length() > 0.25f && _pause > -12) { Turn(to, dt, 4); _p.Play("zombie_walk", 0.7f); return to.Normalized() * 0.8f; } _goal = null; _pause = Game.Dice.Range(1.5f, 5); return Vector2.Zero; }
		bool Fit(Cell c) => Game.Lab.Hallway(c) && Game.Lab.Floor(c) == Game.Lab.Floor(Cell); var ways = Cell.Sides.Where(s => Fit(Cell + s)).ToList(); if (ways.Count > 1) ways.RemoveAll(s => s.X == -_beat.X && s.Y == -_beat.Y); if (ways.Count == 0) { _pause = 4; return Vector2.Zero; }
		_beat = ways.Contains(_beat) && Game.Dice.Chance(0.75f) ? _beat : Game.Dice.Pick(ways); var end = Cell; for (var i = Game.Dice.Int(4, 11); i > 0 && Fit(end + _beat); i--) end += _beat; _goal = end; _pause = 0; return Vector2.Zero;
	}
	public override void Hurt(Hit h) { base.Hurt(h); if (!Dead && _s != S.Rise && h.Force >= 4.5f) { _s = S.Reel; _t = 0; _p.Play("hit_front", 1.6f, false, true); } }
	protected override void Die(Hit h)
	{
		base.Die(h); if (Burst(h)) return; Face = Yaw(-h.Dir); _p.Rotation = new(0, Snap(Face), 0); _p.Play(Game.Dice.Pick(["death_back", "death_front", "death_crumple"]), 1.7f, false, true); Sfx.Play("die", -8, 0.8f); Game.Bury(this, _p);
	}
}

/// <summary>The security chief, after the incident. Slams, and runs through furniture.</summary>
public partial class Brute : Foe
{
	protected override bool Red => true;
	private Puppet _p = null!; private enum S { Sleep, Roar, Walk, Slam, Charge, Dizzy } private S _s; private float _t, _rest = 3; private bool _hit; private Vector2 _way;
	public override void Begin()
	{
		MaxHp = Hp = 260 * Game.Tough; Radius = 0.62f; Tall = 2.3f; Worth = 9; Speed = 1.7f; _p = Puppet.Create("res://assets/characters/brute/brute.glb", new(1f, 0.4f, 0.1f, 0.5f)); _p.Scale = Vector3.One * 1.22f; AddChild(_p); Skin(_p.Skins); _p.Play("idle_monster"); Position = Foot;
	}
	protected override void Woken() { _s = S.Roar; _p.Play("roar", 1.5f, false); Sfx.Play("scream", -8, 0.55f); Game.View.Shake(0.4f); }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; var v = Vector2.Zero;
		switch (_s)
		{
			case S.Roar: Turn(Toward, dt); if (_p.Done) _s = S.Walk; break;
			case S.Walk:
				if (Hero.Dead) { _p.Play("idle_monster"); break; } var w = Way(); v = w * Speed; Turn(w, dt, 5); _p.Play("walk_heavy", 1f);
				if (Far < 2.3f) { _s = S.Slam; _hit = false; _p.Play("brute_slam", 1.05f, false, true); _way = At + Toward * 1.5f; Game.Warn(_way, 2.1f, _p.Length("brute_slam") * 0.52f / 1.05f); }
				else if (_rest < 0 && Far is > 3.5f and < 9 && Eyes(Hero)) { _s = S.Charge; _t = 0; _hit = false; _way = Toward; _p.Play("roar", 3.4f, false, true); Sfx.Play("scream", -10, 0.8f); }
				break;
			case S.Slam:
				if (!_hit && _p.Part >= 0.52f) { _hit = true; Game.Bits.Splinters(Game.On(_way, 0.2f), 16, [new(0.3f, 0.32f, 0.34f)]); Game.View.Shake(0.7f); Sfx.Play("boom", -10, 1.5f); Game.World.Stains.Add(_way, 1.3f, 2, 0.5f); Game.Smash(_way, 2.1f, 36 * Game.Mean, this); }
				if (_p.Done) { _s = S.Walk; } break;
			case S.Charge:
				if (_t < 0.95f) { _way = Toward; Turn(_way, dt, 14); break; } _p.Play("brute_run", 1.7f); v = _way * 8f; var before = At; Game.Trample(At + _way * 0.7f, 0.9f); Move(v, dt); v = Vector2.Zero; if (Game.Dice.Chance(dt * 9)) Game.View.Shake(0.2f);
				if (!_hit && Far < 1.35f) { _hit = true; Hero.Hurt(new Hit(38 * Game.Mean, _way, 13, ByHero: false)); }
				if (_t > 1.9f || (_t > 1.05f && At.DistanceTo(before) < 4 * dt)) { var wall = _t < 1.9f; _s = S.Dizzy; _t = wall ? -0.9f : 0.5f; _rest = 5; if (wall) { Game.View.Shake(0.6f); Sfx.Play("clank", 2, 0.5f); } }
				break;
			case S.Dizzy: _p.Play("idle_monster", 0.8f); if (_t > 0.8f) _s = S.Walk; break;
		}
		Move(v, dt); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	public override void Hurt(Hit h) => base.Hurt(h with { Force = h.Force * 0.25f });
	protected override void Die(Hit h) { base.Die(h); Game.Drop(PickupKind.Health, At); _p.Play("death_front", 1.3f, false, true); Sfx.Play("scream", -6, 0.5f); Game.Bury(this, _p); }
}

/// <summary>Plague flower. Grows staff and equipment until somebody disagrees.</summary>
public partial class Nest : Foe
{
	private Puppet _p = null!; private float _next = 1.5f; private bool _burst, _star; private Node3D _sigil = null!; private readonly List<MeshInstance3D> _garden = [];
	private string C(string pod, string star) => _star ? star : pod;
	protected override float Sight => 9; protected override float Blink => 0.3f; public override bool Rooted => true;
	public override void Begin()
	{
		MaxHp = Hp = 330 * Game.Tough; Radius = 0.75f; Tall = 1.9f; Worth = 14; Solid = true; _star = Game.Dice.Chance(0.5f); _p = Puppet.Create(C("res://assets/characters/nest/nest.glb", "res://assets/characters/starfloater/starfloater.glb"), new(0.2f, 1f, 0.7f, 0.7f)); _p.Scale = Vector3.One * (_star ? 1.5f : 1.35f); AddChild(_p); Skin(_p.Skins); _p.Play(C("pod_idle", "star_float")); Position = Foot; _sigil = Game.Sigil(At, 3.1f, Eldritch.Glow);
		for (var i = 0; i < 9; i++) { var p = At + Vector2.Right.Rotated(i * Mathf.Tau / 9 + Game.Dice.Range(-0.2f, 0.2f)) * Game.Dice.Range(1.5f, 3.6f); if (Game.Lab.Walkable(new(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y)))) _garden.Add(Game.Weed(p, Game.Dice.Range(0.6f, 1.7f))); }
	}
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; Shove = Vector2.Zero; if (_p.Done) _p.Play(C("pod_idle", "star_float")); if (_p.Now == C("pod_burst", "star_beam") && !_burst && _p.Part > 0.42f) { _burst = true; Birth(); }
		if (Awake && !Hero.Dead && Far < 13 && (_next -= dt) < 0) { _next = Mathf.Max(6, 11 - Game.Depth * 0.6f); if (Game.Actors.OfType<Foe>().Count(f => f.Awake && f.At.DistanceTo(At) < 14) < 3 + Game.Depth / 2) { _burst = false; _p.Play(C("pod_burst", "star_beam"), 1f, false, true); } }
		_p.Tick(dt);
	}
	private void Birth()
	{
		Sfx.Play("goo", 2, 0.7f); Game.Bits.Goo(Chest, Vector3.Up, 24); for (var i = 0; i < 1; i++) { var d = Toward.Rotated(Game.Dice.Range(-1.3f, 1.3f)); Foe f = Game.Dice.Chance(0.6f) ? Game.Dice.Chance(0.4f) ? new DeepOne() : new Infected() : new LivingGear { Kind = Game.Dice.Pick([GearKind.Centrifuge, GearKind.Centrifuge, GearKind.GasCylinder]) }; Game.Spawn(f, At + d * 1.3f, true); f.Shove = d * 8; }
	}
	public override void Hurt(Hit h) { base.Hurt(h with { Force = 0 }); if (!Dead && _p.Now == C("pod_idle", "star_float")) _p.Play(C("pod_hit", "star_hit"), 1.4f, false, true); }
	protected override void Die(Hit h)
	{
		base.Die(h); _sigil.QueueFree(); foreach (var w in _garden) Game.Shrivel(w); Hero.Scare(-0.3f); _p.Play(C("pod_death", "star_death"), 1.4f, false, true); Sfx.Play("screech", 0, 0.5f); Sfx.Play("boom", -8, 1.2f); Game.View.Shake(0.9f); Game.Freeze(0.12f); Game.Flash(Chest, Eldritch.Glow, 10, 11, 0.6f); Game.World.Stains.Add(At, 7, 0, -0.75f); Game.World.Stains.Add(At, 3, 1, 1); Game.Crumble(this, _p); Game.NestDown(At);
	}
}

/// <summary>What waits in Containment Zero: <see cref="PatientZero"/> or <see cref="Dreamer"/>, in turns.</summary>
public abstract partial class Boss : Foe
{
	/// <summary>`Room` is what the sign on its door says</summary>
	public abstract string Title { get; } public abstract string Room { get; } public abstract string Epitaph { get; }
	protected Puppet Body = null!; protected int Phase = 1; protected override float Sight => 13; protected override float Blink => 0.02f; public override bool Rooted => true;
	protected void Build(string model, float hp, Color rim, Color light) { MaxHp = Hp = hp * Game.Tough; Worth = 40; Body = Puppet.Create(model, rim); AddChild(Body); Skin(Body.Skins); Body.Play("Sleep"); Position = Foot; AddChild(new OmniLight3D { Position = new(0, 4.2f, 1.6f), LightColor = light, LightEnergy = 4.5f, OmniRange = 7, LightVolumetricFogEnergy = 0.2f }); }
	protected override void Woken() { Game.Boss = this; Roar(); }
	protected abstract void Roar();
	protected void Quake(Vector2 at, float r, float damage)
	{
		Game.Smash(at, r, damage * Game.Mean, this); Game.View.Shake(1); Sfx.Play("boom", -4, 0.9f); Game.Bits.Splinters(Game.On(at, 0.2f), 26, [new(0.25f, 0.27f, 0.3f), new(0.4f, 0.1f, 0.2f)], 7); Game.World.Stains.Add(at, r, 2, 0.6f); Game.Flash(Game.On(at, 1), new(1f, 0.5f, 0.3f), 7, 9, 0.25f); if (Phase > 1) for (var i = 0; i < 6; i++) Game.Shoot(at, Vector2.Right.Rotated(i * Mathf.Tau / 6) * 4.5f, 14 * Game.Mean, Eldritch.Mind, 0.15f);
	}
	public override void Hurt(Hit h) => base.Hurt(h with { Force = 0 });
	protected override void Die(Hit h) { base.Die(h); Position = Foot; Body.Play("Death", 1, false, true); Sfx.Play("scream", 3, 0.35f); Game.Freeze(0.35f); Game.View.Shake(1); Game.Bury(this, Body); Game.Won(this); }
}

/// <summary>
/// The old one from BadMonsters. It never hurries: it walks, and the floor does the rest. From afar it dreams tentacles up under the hero and
/// sends slow, seeking thoughts; near it, everything on its face reaches out. Being looked at by it costs sanity.
/// </summary>
public partial class Dreamer : Boss
{
	public override string Title => "THE DREAMER"; public override string Room => "THE SLEEPING CELL"; public override string Epitaph => "IT WILL DREAM OF YOU NOW";
	private enum S { Sleep, Roar, Walk, Claw, Fists, Face, Summon } private S _s; private float _t, _rest = 2.5f, _next; private bool _hit; private Vector2 _to; private int _count;
	public override void Begin() { Radius = 1.3f; Tall = 4.2f; Speed = 1.9f; Build("res://assets/monsters/dreamer.glb", 1700, new(0.2f, 0.9f, 0.65f, 0.6f), new(0.45f, 1f, 0.75f)); }
	protected override void Roar() { Hero.Scare(0.2f); _s = S.Roar; _hit = false; Body.Play("Roar", 1, false, true); }
	private void Do(S s, string clip, float speed) { _s = s; _t = 0; _hit = false; _count = 0; Body.Play(clip, speed, s == S.Summon, true); }
	private bool Lands(string clip, float at) { if (_hit || Body.Part * Body.Length(clip) < at) return false; return _hit = true; }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; var v = Vector2.Zero; if (!Awake) { Body.Tick(dt); return; } var wild = Phase > 1;
		if (!Hero.Dead && Hero.Aim.Dot(-Toward) > 0.8f && Eyes(Hero)) Hero.Scare(0.007f * dt); // don't look
		switch (_s)
		{
			case S.Roar: Turn(Toward, dt, 2); if (Lands("Roar", 0.899f)) { Sfx.Play("scream", 2, 0.3f); Sfx.Play("screech", -2, 0.3f); Game.View.Shake(1); if (wild) for (var i = 0; i < 8; i++) Game.Erupt(At + Vector2.Right.Rotated(i * Mathf.Tau / 8) * 3.6f, 0.7f, 15 * Game.Mean); } if (Body.Done) _s = S.Walk; break;
			case S.Walk:
				if (Hero.Dead) { Body.Play("Eat"); break; } var w = Way(); v = w * Speed * (wild ? 1.35f : 1); Turn(w, dt, 2.5f); Body.Play("Run", v.Length() / 2.59f); if (_rest > 0) break;
				if (Far < 3.6f) { var u = Game.Dice.Unit(); if (u < 0.4f) { Do(S.Claw, "Attack", 1); _to = At + Toward * 2.3f; Game.Warn(_to, 1.9f, 0.788f); } else if (u < 0.7f) { Do(S.Fists, "Attack2", 1); _to = At + Toward * 2; Game.Warn(_to, 3, 0.985f); } else { Do(S.Face, "Attack3", 0.8f); Game.Warn(At, 4, 0.728f / 0.8f); } }
				else if (Far > 5.5f || Game.Dice.Chance(0.3f)) { Do(S.Summon, "Summon", 1); Sfx.Play("goo", -2, 0.4f); }
				break;
			case S.Claw: if (Lands("Attack", 0.788f)) { Game.Smash(_to, 1.9f, 34 * Game.Mean, this); Sfx.Play("hit", 3, 0.45f); } End(1.2f); break;
			case S.Fists: // the blow runs on through the floor towards the hero
				if (Lands("Attack2", 0.985f)) { Quake(_to, 3, 34); var d = (Hero.At - At).Normalized(); foreach (var turn in wild ? (float[])[-0.45f, 0, 0.45f] : [0]) for (var i = 0; i < 5; i++) Game.Erupt(At + d.Rotated(turn) * (4.6f + i * 1.7f), 0.45f + i * 0.13f, 15 * Game.Mean); } End(1.5f); break;
			case S.Face: if (Lands("Attack3", 0.728f)) { Game.Smash(At, 4, 24 * Game.Mean, this); Hero.Scare(0.06f); Sfx.Play("goo", 0, 0.6f); Game.View.Shake(0.5f); } End(1.3f); break;
			case S.Summon:
				Turn(Toward, dt, 2); if (_t > 0.6f && (_next -= dt) < 0 && _count < (wild ? 7 : 5)) { _next = wild ? 0.42f : 0.55f; _count++; Game.Erupt(Hero.At + Hero.Velocity * 0.45f, 0.8f, 16 * Game.Mean); if (_count % 2 == 0) Game.Shoot(At + Toward * 1.6f, Toward.Rotated(Game.Dice.Range(-0.7f, 0.7f)) * 4.2f, 14 * Game.Mean, Eldritch.Mind, 0.2f, 1.3f); }
				if (_t > (wild ? 4 : 4.2f)) { if (wild && Game.Actors.Count(a => a is MindEater or DeepOne && !a.Dead && a.Off(this) < 25) < 3) Game.Spawn(Game.Dice.Chance(0.5f) ? new MindEater() : new DeepOne(), At + Toward.Rotated(1.4f) * 3, true); _s = S.Walk; _rest = wild ? 1.2f : 2.2f; } break;
		}
		Move(v, dt); Body.Rotation = new(0, Snap(Face), 0); Body.Tick(dt); if (Phase == 1 && Hp < MaxHp * 0.5f && _s == S.Walk) { Phase = 2; Roar(); }
	}
	private void End(float rest) { if (!Body.Done) return; _s = S.Walk; _rest = rest * (Phase > 1 ? 0.6f : 1); }
}

/// <summary>Patient Zero. The Gaper from BadMonsters, and worse for having been studied.</summary>
public partial class PatientZero : Boss
{
	public override string Title => "PATIENT ZERO"; public override string Room => "CONTAINMENT ZERO"; public override string Epitaph => "THAT WHICH IS DEAD WILL BE BILLED AGAIN";
	private enum S { Sleep, Roar, Walk, Bite, Smash, Leap, Spit } private S _s; private float _t, _rest = 2, _spit; private bool _hit; private Vector2 _from, _to;
	public override void Begin() { Radius = 1.15f; Tall = 3; Speed = 2.1f; Build("res://assets/monsters/patient_zero.glb", 1500, new(0.45f, 0.3f, 1f, 0.7f), new(0.75f, 0.5f, 1f)); }
	protected override void Roar() { Hero.Scare(0.15f); _s = S.Roar; _hit = false; Body.Play("Roar", 1.25f, false, true); }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; var v = Vector2.Zero; if (!Awake) { Body.Tick(dt); return; }
		switch (_s)
		{
			case S.Roar:
				Turn(Toward, dt, 3); if (!_hit && Body.Part > 0.26f) { _hit = true; Sfx.Play("scream", 2, 0.4f); Sfx.Play("screech", 0, 0.4f); Game.View.Shake(1); if (Phase > 1) for (var i = 0; i < 2; i++) { var d = Vector2.Right.Rotated(i * Mathf.Pi + 0.7f); Game.Spawn(i % 2 == 0 ? new DeepOne() : new Infected(), At + d * 2.4f, true); } }
				if (Body.Done) _s = S.Walk; break;
			case S.Walk:
				if (Hero.Dead) { Body.Play("Eat"); break; } var w = Way(); v = w * Speed * (Phase > 1 ? 1.35f : 1); Turn(w, dt, 4); Body.Play("Run", v.Length() / 4.54f); if (_rest > 0) break;
				if (Far < 3.2f) { var smash = Game.Dice.Chance(0.45f); _s = smash ? S.Smash : S.Bite; _hit = false; Body.Play(smash ? "Attack3" : "Attack", 0.85f, false, true); _to = At + Toward * (smash ? 1.7f : 2.2f); Game.Warn(_to, smash ? 3 : 1.7f, (smash ? 1.052f : 0.709f) / 0.85f); }
				else if (Far > 5 && Game.Dice.Chance(0.5f)) { _s = S.Leap; _t = 0; _hit = false; _from = At; _to = Hero.At; Body.Play("Leap", 1.25f, false, true); Game.Warn(_to, 2.7f, 1.086f / 1.25f + 0.28f); }
				else { _s = S.Spit; _t = 0; _spit = 0; Body.Play("Threaten", 1.6f, false, true); }
				break;
			case S.Bite: if (Body.Part < 0.3f) Turn(_to - At, dt, 8); if (!_hit && Body.Part * Body.Length("Attack") >= 0.709f) { _hit = true; Game.Smash(_to, 1.7f, 36 * Game.Mean, this); Sfx.Play("hit", 3, 0.5f); } End(1.1f); break;
			case S.Smash: if (!_hit && Body.Part * Body.Length("Attack3") >= 1.052f) { _hit = true; Quake(_to, 3, 32); if (Phase > 1) for (var i = 0; i < 6; i++) Game.Erupt(Hero.At + Vector2.Right.Rotated(i * Mathf.Tau / 6) * (i == 0 ? 0 : 2.6f), 0.8f + 0.05f * i, 15 * Game.Mean); } End(1.4f); break;
			case S.Leap:
				Turn(_to - _from, dt, 8); var air = Mathf.Clamp((_t - 0.45f) / 0.68f, 0, 1); At = _from.Lerp(_to, air); (At.X, At.Y) = Game.Lab.Push(At.X, At.Y, Z, Radius); Position = new(At.X, Z + Mathf.Sin(air * Mathf.Pi) * 2.2f, At.Y); if (air >= 1 && !_hit) { _hit = true; Quake(At, 2.7f, 30); } End(1.2f); break;
			case S.Spit:
				Turn(Toward, dt, 5); if (_t > 0.45f && (_spit -= dt) < 0 && _t < 1.5f) { _spit = 0.34f; var n = Phase > 1 ? 2 : 1; for (var i = 0; i < n; i++) { var d = Dir(Face).Rotated((i - (n - 1) / 2f) * 0.35f + Mathf.Sin(_t * 9) * 0.5f); Game.Shoot(At + d * 1.4f, d * 5.5f, 16 * Game.Mean, Eldritch.Spit, 0.17f); } Sfx.Play("goo", -6, 1.4f); } End(1); break;
		}
		if (_s != S.Leap) Move(v, dt); Body.Rotation = new(0, Snap(Face), 0); Body.Tick(dt); if (Phase == 1 && Hp < MaxHp * 0.5f && _s == S.Walk) { Phase = 2; Roar(); }
	}
	private void End(float rest) { if (!Body.Done) return; _s = S.Walk; _rest = rest * (Phase > 1 ? 0.55f : 1); Position = Foot; }
}
