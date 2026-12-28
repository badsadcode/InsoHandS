using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>From the basement below the basement. Hops, claws, and spits from a distance.</summary>
public partial class DeepOne : Foe
{
	private Puppet _p = null!; private enum S { Sleep, Rise, Chase, Claw, Crouch, Hop, Spit, Reel } private S _s; private float _t, _rest = 1; private bool _hit; private Vector2 _from, _to;
	public override void Begin()
	{
		MaxHp = Hp = 72 * Game.Tough; Radius = 0.38f; Tall = 1.8f; Worth = 3; Speed = 2f; Face = Game.Dice.Range(0, 6.2f); _p = Puppet.Create("res://assets/characters/deepone/deepone.glb", new(0.2f, 1f, 0.8f, 0.6f)); AddChild(_p); Skin(_p.Skins); _p.Play("fish_idle"); if (Awake) _s = S.Chase; Position = Foot;
	}
	protected override void Woken() { Go(S.Rise); if (!Sfx.Play("deepone_croak", -3)) Sfx.Play("screech", -12, 0.6f); }
	private void Go(S s) { _s = s; _t = 0; _hit = false; }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; var v = Vector2.Zero; var high = 0f;
		switch (_s)
		{
			case S.Rise: Turn(Toward, dt); if (_t > 0.35f) Go(S.Chase); break;
			case S.Chase:
				if (Hero.Dead) { _p.Play("fish_idle"); break; } var w = Way(); v = w * Speed; Turn(w, dt); _p.Play("fish_walk", 1f); if (Far < 1.35f) { Go(S.Claw); _p.Play("claw", 1f, false, true); break; }
				if (_rest > 0 || !Clear(Hero.At)) break; if (Far is > 2.4f and < 5.2f) { Go(S.Crouch); _to = Hero.At; _p.Play("fish_hop", 0.65f, false, true); Game.Warn(_to, 1.15f, 1.03f); } else if (Far is > 5.2f and < 9) { Go(S.Spit); _p.Play("eld_spit", 1.9f, false, true); } break;
			case S.Claw: if (_p.Part < 0.45f) { Turn(Toward, dt, 6); v = Toward * 1.4f; } if (!_hit && _p.Part >= 0.5f) { _hit = true; if (Far < 1.6f && Mathf.Abs(Dir(Face).AngleTo(Toward)) < 1.1f) Hero.Hurt(new Hit(20 * Game.Mean, Toward, 6, ByHero: false)); } if (_p.Done) Go(S.Chase); break;
			case S.Crouch: Turn(_to - At, dt, 14); if (_t > 0.65f) { _from = At; Go(S.Hop); } break;
			case S.Hop:
				var u = Mathf.Min(1, _t / 0.38f); high = Mathf.Sin(u * Mathf.Pi) * 1.5f; Move((_from.Lerp(_to, u) - At) / Mathf.Max(dt, 0.001f), dt); if (u >= 1) { Game.Smash(At, 1.15f, 24 * Game.Mean, this); Sfx.Play("goo", -4, 0.8f); Game.Bits.Goo(Position, Vector3.Up, 10); Game.World.Stains.Add(At, 0.8f, 1, 0.7f); _rest = Game.Dice.Range(1.8f, 3.4f); Go(S.Reel); } break;
			case S.Spit: Turn(Toward, dt, 10); if (!_hit && _p.Part > 0.5f) { _hit = true; { var d = Toward; Game.Shoot(At + d * 0.5f, d * 6, 18 * Game.Mean, Eldritch.Spit, 0.13f); } Sfx.Play("goo", -8, 1.6f); } if (_p.Done) { _rest = Game.Dice.Range(3.5f, 6); Go(S.Chase); } break;
			case S.Reel: if (_t > 0.35f) Go(S.Chase); break;
		}
		if (_s != S.Hop) Move(v, dt); Position = new(At.X, Z + high, At.Y); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	public override void Hurt(Hit h) { base.Hurt(h); if (!Dead && _s != S.Hop && h.Force >= 5) { Go(S.Reel); _p.Play("eld_hit", 2, false, true); } }
	protected override void Die(Hit h) { base.Die(h); if (Burst(h)) return; Position = Foot; Face = Yaw(-h.Dir); _p.Rotation = new(0, Snap(Face), 0); _p.Play("eld_death", 2, false, true); Sfx.Play("die", -6, 0.6f); Game.Bury(this, _p); }
}

/// <summary>Keeps away, thinks loudly, and is somewhere else as soon as one gets close.</summary>
public partial class MindEater : Foe
{
	private Puppet _p = null!; private enum S { Sleep, Drift, Cast, Sink, Gone } private S _s; private float _t, _rest = 1, _slip; private int _shots; private float _circle = 1, _deep; private OmniLight3D _light = null!;
	public override bool Buried => _s == S.Gone; protected override float Sight => 9;
	public override void Begin()
	{
		MaxHp = Hp = 95 * Game.Tough; Radius = 0.36f; Tall = 1.9f; Worth = 6; Speed = 1.8f; Face = Game.Dice.Range(0, 6.2f); _p = Puppet.Create("res://assets/characters/mindeater/mindeater.glb", new(0.75f, 0.35f, 1f, 0.8f)); AddChild(_p); Skin(_p.Skins); _p.Play("eld_hover"); Position = Foot;
		AddChild(_light = new OmniLight3D { Position = new(0, 1.8f, 0.4f), LightColor = Eldritch.Mind, LightEnergy = 1.3f, OmniRange = 4, LightVolumetricFogEnergy = 1.5f }); if (Awake) _s = S.Drift;
	}
	protected override void Woken() { Go(S.Drift); if (!Sfx.Play("mindeater", -3)) Sfx.Play("scream", -14, 1.7f); }
	private void Go(S s) { _s = s; _t = 0; _shots = 0; }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; _slip -= dt; var v = Vector2.Zero;
		switch (_s)
		{
			case S.Drift:
				_deep = Mathf.MoveToward(_deep, 0, dt * 5); if (Hero.Dead) { _p.Play("eld_hover"); break; } var sees = Clear(Hero.At); Turn(sees ? Toward : Way(), dt, 6); if (Game.Dice.Chance(dt * 0.4f)) _circle = -_circle;
				v = (sees ? Toward * (Far > 7 ? 1 : Far < 4.5f ? -1 : 0) + Toward.Orthogonal() * _circle * 0.6f : Way()) * Speed; _p.Play("eld_glide"); if (Far < 2.3f && _slip < 0) { Slip(); break; } if (sees && _rest < 0 && Far < 10) { Go(S.Cast); _p.Play("mind_blast", 1.2f, false, true); } break;
			case S.Cast:
				Turn(Toward, dt, 9); if (_p.Part > 0.4f + _shots * 0.2f && _shots < 2) { var d = Toward.Rotated((_shots - 0.5f) * 1.2f); Game.Shoot(At + d * 0.6f, d * 3.3f, 18 * Game.Mean, Eldritch.Mind, 0.17f, 2.1f); Sfx.Play("blip", -5, 0.45f); Hero.Scare(0.015f); _shots++; }
				if (_p.Done) { _rest = Game.Dice.Range(2.6f, 4.2f); if (Game.Dice.Chance(0.35f)) for (var i = 0; i < 2; i++) Game.Erupt(Hero.At + Vector2.Right.Rotated(Game.Dice.Range(0, 6.28f)) * i * 1.4f, 0.8f + i * 0.2f, 20 * Game.Mean); Go(S.Drift); } break;
			case S.Sink: _deep = Mathf.Min(1, _t / 0.28f); if (_t > 0.28f) { Go(S.Gone); Solid = _p.Visible = _light.Visible = false; } break;
			case S.Gone: if (_t < 0.55f) break; At = Elsewhere(); Solid = _p.Visible = _light.Visible = true; Puddle(); Face = Yaw(Toward); _rest = 0.35f; Go(S.Drift); break;
		}
		Move(v, dt); _p.Position = new(0, 0.12f + 0.08f * Mathf.Sin(Clock * 2) - _deep * 2.2f, 0); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	private void Slip() { Go(S.Sink); _slip = 2.4f; Puddle(); }
	private void Puddle() { Sfx.Play("goo", -5, 0.5f); Game.World.Stains.Add(At, 0.9f, 1, 0.8f); Game.Bits.Goo(Foot + Vector3.Up * 0.1f, Vector3.Up, 14); }
	private Vector2 Elsewhere()
	{
		for (var i = 0; i < 30; i++) { var p = Hero.At + Vector2.Right.Rotated(Game.Dice.Range(0, 6.28f)) * Game.Dice.Range(4.2f, 6.5f); if (Game.Lab.Walkable(new(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y))) && Game.Lab.Sees(Hero.At.X, Hero.At.Y, Hero.Z + 1.2f, p.X, p.Y, Game.Lab.Ground(p.X, p.Y) + 1.2f)) { var (x, y) = Game.Lab.Push(p.X, p.Y, Game.Lab.Ground(p.X, p.Y), Radius); Z = Game.Lab.Ground(x, y); return new(x, y); } } return At;
	}
	public override void Hurt(Hit h) { base.Hurt(h); if (!Dead && _slip < 0 && _s is S.Drift or S.Cast && !Dead && _slip < 0) Slip(); }
	protected override void Die(Hit h) { base.Die(h); Hero.Scare(-0.12f); _p.Visible = true; _p.Position = Vector3.Zero; _p.Play("eld_death", 1.8f, false, true); Sfx.Play("scream", -8, 1.5f); Game.Flash(Chest, Eldritch.Mind, 6, 7, 0.4f); Game.Bury(this, _p); }
}

/// <summary>Dead, dreaming, and awake now. Whatever it slams, something answers from below.</summary>
public partial class StarSpawn : Foe
{
	private Puppet _p = null!; private enum S { Sleep, Roar, Walk, Slam, Call } private S _s; private float _t, _rest = 2; private bool _hit; private Vector2 _to; protected override float Blink => 0.35f;
	public override void Begin() { MaxHp = Hp = 340 * Game.Tough; Radius = 0.7f; Tall = 2.7f; Worth = 11; Speed = 1.5f; _p = Puppet.Create("res://assets/characters/starspawn/starspawn.glb", new(0.2f, 1f, 0.6f, 0.6f)); _p.Scale = Vector3.One * 1.3f; AddChild(_p); Skin(_p.Skins); _p.Play("eld_idle"); Position = Foot; }
	protected override void Woken() { Go(S.Roar); _p.Play("roar", 1.4f, false); if (!Sfx.Play("starspawn_roar", 2)) Sfx.Play("scream", -5, 0.42f); Game.View.Shake(0.5f); Hero.Scare(0.08f); }
	private void Go(S s) { _s = s; _t = 0; _hit = false; }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _rest -= dt; var v = Vector2.Zero;
		switch (_s)
		{
			case S.Roar: Turn(Toward, dt); if (_p.Done) Go(S.Walk); break;
			case S.Walk:
				if (Hero.Dead) { _p.Play("eld_idle"); break; } var w = Way(); v = w * Speed; Turn(w, dt, 5); _p.Play("eld_walk", 1.1f); Game.Trample(At + w * 0.6f, 0.8f);
				if (Far < 2.7f) { Go(S.Slam); _p.Play("tentacle_slam", 1.05f, false, true); _to = At + Toward * 1.7f; Game.Warn(_to, 2, _p.Length("tentacle_slam") * 0.5f / 1.05f); } else if (_rest < 0 && Far < 10) { Go(S.Call); _p.Play("tentacle_flare", 1.7f, false, true); Sfx.Play("screech", -6, 0.4f); } break;
			case S.Slam:
				if (!_hit && _p.Part >= 0.5f) { _hit = true; Game.Smash(_to, 2, 38 * Game.Mean, this); Game.View.Shake(0.8f); Sfx.Play("boom", -9, 1.2f); Game.Bits.Splinters(Game.On(_to, 0.2f), 14, [new(0.3f, 0.32f, 0.34f)]); Game.World.Stains.Add(_to, 1.4f, 1, 0.8f); var d = (_to - At).Normalized(); for (var i = 1; i <= 3; i++) Game.Erupt(_to + d * i * 1.7f, 0.15f + i * 0.17f, 22 * Game.Mean); } if (_p.Done) Go(S.Walk); break;
			case S.Call:
				Turn(Toward, dt, 4); if (!_hit && _p.Part > 0.35f) { _hit = true; Game.Erupt(Hero.At, 0.75f, 24 * Game.Mean); for (var i = 0; i < 5; i++) Game.Erupt(Hero.At + Vector2.Right.Rotated(i * Mathf.Tau / 5 + Clock) * 2.4f, 0.95f, 24 * Game.Mean); } if (_p.Done) { _rest = 5; Go(S.Walk); } break;
		}
		Move(v, dt); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	public override void Hurt(Hit h) => base.Hurt(h with { Force = h.Force * 0.2f });
	protected override void Die(Hit h) { base.Die(h); Game.Drop(PickupKind.Health, At); Hero.Scare(-0.15f); _p.Play("eld_death", 1.4f, false, true); Sfx.Play("scream", -4, 0.4f); Game.View.Shake(0.7f); Game.Bury(this, _p); }
}

/// <summary>Human resources. Kneels around a nest and feeds it; get between them, and they pray at you instead.</summary>
public partial class Cultist : Foe
{
	private Puppet _p = null!; private float _t, _rest = 1.2f, _mote; private bool _hit, _cast; public Nest? Idol; protected override float Sight => 5;
	public override void Begin()
	{
		MaxHp = Hp = 38 * Game.Tough; Radius = 0.35f; Tall = 1.5f; Worth = 2; _p = Puppet.Create("res://assets/characters/cultist/cultist.glb", new(0.3f, 1f, 0.7f, 0.5f)); AddChild(_p); Skin(_p.Skins); Face = Idol != null ? Yaw(Idol.At - At) : 0; _p.Play("kneel_worship"); Position = Foot;
	}
	protected override void Woken() { _p.Play("mad_laugh", 1.6f, false, true); Sfx.Play("scream_short", -14, 1.2f); }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt;
		if (Idol is { Dead: false } n) { if (n.Hp < n.MaxHp) n.Hp = Mathf.Min(n.MaxHp, n.Hp + 7 * dt); if ((_mote -= dt) < 0) { _mote = 0.12f; var u = Game.Dice.Unit(); var p = At.Lerp(n.At, u); Game.Bits.Mote(new(p.X, Z + 0.4f + Mathf.Sin(u * Mathf.Pi) * 0.9f, p.Y), Eldritch.Glow); } }
		if (Awake && !Hero.Dead)
		{
			Turn(Toward, dt, 6); _rest -= dt; var ready = _p.Done || _p.Now == "chant_sway";
			if (_cast) { if (!_hit && _p.Part > 0.45f) { _hit = true; Game.Erupt(Hero.At, 0.8f, 18 * Game.Mean); Sfx.Play("blip", -8, 0.4f); } if (_p.Done) { _cast = false; _rest = Game.Dice.Range(2.4f, 4.4f); _p.Play("chant_sway"); } }
			else if (ready) { _p.Play("chant_sway"); if (_rest < 0 && Far < 10 && Eyes(Hero)) { _cast = true; _hit = false; _p.Play("tome_cast", 2.6f, false, true); } }
		}
		Move(Vector2.Zero, dt); _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt);
	}
	protected override bool Red => true;
	protected override void Die(Hit h) { base.Die(h); if (Burst(h)) return; Face = Yaw(-h.Dir); _p.Rotation = new(0, Snap(Face), 0); _p.Play(Game.Dice.Pick(["death_back", "death_front"]), 1.7f, false, true); Sfx.Play("die", -8, 1); Game.Bury(this, _p); }
}

/// <summary>Is not there. Touching it still counts.</summary>
public partial class Phantom : Foe
{
	private Puppet _p = null!; private float _age; public override void Begin()
	{
		MaxHp = Hp = 1; Radius = 0.4f; Worth = 0; Speed = 2.9f; Solid = false; Awake = true; _p = Puppet.Create($"res://assets/characters/{Game.Dice.Pick(["deepone/deepone", "mindeater/mindeater", "infected_coat/infected_coat"])}.glb", new(0.7f, 0.3f, 1f, 1)); AddChild(_p); Skin(_p.Skins); _p.Play(_p.Has("fish_walk") ? "fish_walk" : _p.Has("eld_glide") ? "eld_glide" : "zombie_run", 1.6f); foreach (var s in _p.Skins) { s.Transparency = 0.55f; s.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } Position = Foot;
	}
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _age += dt; At += Toward * Speed * dt; Turn(Toward, dt); Z = Mathf.Lerp(Z, Hero.Z, dt * 3); Position = Foot + Vector3.Up * 0.05f; _p.Rotation = new(0, Snap(Face), 0); _p.Tick(dt); if (Far < 0.7f && !Hero.Dead) { if (!Hero.Untouchable) { Hero.Scare(0.09f); Game.View.Shake(0.4f); Sfx.Play("scream_short", -8, 1.6f); } Vanish(); } else if (_age > 9) Vanish();
	}
	private void Vanish() { Dead = true; for (var i = 0; i < 16; i++) Game.Bits.Mote(Chest + new Vector3(Game.Dice.Range(-0.4f, 0.4f), Game.Dice.Range(-0.9f, 0.7f), Game.Dice.Range(-0.4f, 0.4f)), Eldritch.Mind); QueueFree(); }
	public override void Hurt(Hit h) { if (!Dead) { Hero.Scare(-0.03f); Vanish(); } }
	protected override void Die(Hit h) { }
}

/// <summary>Colours out of space, and things people hear when they have been down here too long.</summary>
public static class Eldritch
{
	public static readonly Color Glow = new(0.12f, 1f, 0.68f), Spit = new(0.15f, 1f, 0.7f), Mind = new(0.62f, 0.25f, 1f), Wrath = new(1f, 0.22f, 0.4f);
	public static readonly string[] Whispers = ["IT KNOWS YOUR BADGE NUMBER", "THE ANGLES ARE WRONG", "YOU HAVE BEEN HERE BEFORE", "DO NOT COUNT THE EYES", "THE FLOOR IS LISTENING", "HE IS NOT DEAD. HE IS ON BREAK", "THAT WAS NOT THE VENTILATION", "WHO SIGNED YOUR CONTRACT", "THE TIDE IS COMING UP THE STAIRS", "PLEASE WASH YOUR TENTACLES"];
}
