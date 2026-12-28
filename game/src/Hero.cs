using Godot;
namespace InsoHandS;

public sealed record Gun(string Name, string Model, float Damage, float Every, int Magazine, float Reload, int Pellets, float Spread, float Range, float Force, bool Long, bool Endless);

/// <summary>What the player wants, whoever the player is: hands on a keyboard (Game.cs) or the test bot.</summary>
public struct Intent { public Vector2 Move, Aim; /* how much the look climbs per metre, first person only */ public float Slope; public bool Melee, Shoot, Dodge, Reload, Use, Run; public int Swap, Pick; }

/// <summary>Numbers that mutations change.</summary>
public sealed class Traits { public float Speed = 3.2f, Melee = 1, Gun = 1, Reach = 1, Reload = 1, Leech, Volatile, Loot = 1, Venom; public int Extra; public bool Static; }

public partial class Hero : Actor
{
	public static readonly Gun[] Guns =
	[
		new("SERVICE PISTOL", "pistol", 34, 0.45f, 8, 1.6f, 1, 0.02f, 16, 4, false, false),
		new("SHOTGUN", "shotgun", 16, 1.05f, 5, 2.4f, 8, 0.2f, 9, 7, true, false),
		new("ARC CANNON", "arc", 40, 0.55f, 9, 2.2f, 1, 0, 8.5f, 3, true, false),
	];
	private static readonly (string Clip, float At, float Speed, float Damage, float Arc)[] Combo = [("sword_slash", 0.48f, 1.55f, 34, 1.2f), ("sword_backhand", 0.5f, 1.55f, 34, 1.2f), ("great_smash", 0.58f, 1.6f, 70, 1.0f)];

	public Puppet Puppet = null!; public Traits Traits = new(); public readonly bool[] Has = [true, false, false]; public readonly int[] Loaded = [8, 5, 9], Spare = [24, 0, 0];
	public int Weapon, Level = 1, Xp, Kills; public int Need => 6 + Level * 5; public bool HasAxe; public float Reloading { get; private set; } public Vector2 Aim = new(0, 1); public float DodgeWait { get; private set; }
	private readonly Dictionary<string, Node3D> _models = []; private Node3D _hand = null!; private float _cool, _safe, _swing = -1, _combo, _roll, _step, _legs, _swung; private int _hit = -1; private Vector2 _rollDir, _v; private bool _landed; private SpotLight3D _torch = null!; private OmniLight3D _aura = null!; private float _slope, _glare = 1;
	/// <summary>for the hands in first person (Hands.cs): how far the swing is (-1: none), which one, and how long ago the last shot was</summary>
	public float SwingPart => _swing < 0 ? -1 : _swing / (Puppet.Length(Combo[_hit].Clip) / Combo[_hit].Speed); public int SwingKind => _hit; public float SinceShot { get; private set; } = 9; public Vector2 Velocity => _v; public bool Rolling => _roll > 0; public float Roll => _roll; public bool Armed => _swing < 0 && _swung <= 0; public float ReloadPart => Reloading <= 0 ? -1 : 1 - Reloading / Gun.Reload;
	public Vector3 Eye => new(At.X, Z + 1.62f, At.Y);
	/// <summary>0 calm, 1 has understood everything. More damage, and worse company; see Game.Madness.</summary>
	public float Dread { get; private set; }
	public void Scare(float much) => Dread = Mathf.Clamp(Dread + much, 0, 1);
	/// <summary>0..100. Running, rolling and swinging cost it, standing still for a moment brings it back.</summary>
	public float Breath { get; private set; } = 100; private float _winded, _steady, _foot = 1; private int _soles; // steps that still leave blood

	/// <summary>Without the torch the hero sees little and is seen late.</summary>
	public bool Torch = true;
	private bool Spend(float much) { if (Breath < much * 0.6f) return false; Breath = Mathf.Max(0, Breath - much); _winded = 0.7f; return true; }
	/// <summary>0 while walking or just after a shot, 1 after standing still: the shot goes where the cross is</summary>
	public float Steady => _steady;
	public Gun Gun => Guns[Weapon];
	public bool Untouchable => _roll > 0 || _safe > 0;

	public override void Begin()
	{
		MaxHp = Hp = 100; Radius = 0.32f; Tall = 1.7f; Puppet = Puppet.Create("res://assets/characters/hero/hero.glb", new(0.3f, 0.7f, 1f, 0.25f)); AddChild(Puppet); Skins.AddRange(Puppet.Skins); Puppet.Play("pistol_ready"); _hand = Puppet.Hold("hand_r_socket");
		foreach (var n in (string[])["wrench", "axe", "pistol", "shotgun", "arc"]) { var m = Game.Model(n, 1.35f, Vector3.Zero, Vector3.Zero); _hand.AddChild(m); _models[n] = m; }
		AddChild(_torch = new SpotLight3D { Position = new(0, 1.5f, 0), SpotRange = 14, SpotAngle = 30, SpotAngleAttenuation = 0.45f, SpotAttenuation = 0.75f, ShadowBlur = 0.4f, LightSpecular = 0.45f, LightEnergy = 13, LightColor = new(1f, 0.95f, 0.86f), ShadowEnabled = true, ShadowBias = 0.05f, LightVolumetricFogEnergy = 2.2f, RotationOrder = EulerOrder.Yxz });
		AddChild(_aura = new OmniLight3D { Position = new(0, 2.6f, 0.6f), OmniRange = 3, LightEnergy = 0.7f, LightColor = new(1f, 0.9f, 0.78f), LightVolumetricFogEnergy = 0, LightSpecular = 0.2f });
		Position = Foot; Show("pistol");
	}
	private void Show(string model) { foreach (var (n, m) in _models) m.Visible = n == model; }

	public void Act(Intent want, float dt)
	{
		base.Tick(dt); SinceShot += dt; _slope = want.Slope; Puppet.Visible = !Game.View.First; if (Dead) { Puppet.Tick(dt); return; }
		_cool -= dt; _safe -= dt; _combo -= dt; _swung -= dt; DodgeWait = Mathf.Max(0, DodgeWait - dt); var to = want.Aim - At; if (to.LengthSquared() > 0.05f) Aim = to.Normalized();
		if (Reloading > 0 && (Reloading -= dt * Traits.Reload) <= 0) { Reloading = 0; var n = Gun.Endless ? Gun.Magazine : Math.Min(Spare[Weapon], Gun.Magazine - Loaded[Weapon]); if (Gun.Endless) Loaded[Weapon] = n; else { Loaded[Weapon] += n; Spare[Weapon] -= n; } Sfx.Play("clank", -14, 1.6f); }
		if (want.Swap != 0) { var i = want.Swap > 0 ? want.Swap - 1 : Enumerable.Range(1, 3).Select(k => (Weapon + k) % 3).First(k => Has[k]); if (i < 3 && Has[i] && i != Weapon) { Weapon = i; Reloading = 0; _cool = 0.15f; Sfx.Play("clank", -14, 1.3f); } }
		_winded -= dt; if (_winded <= 0) Breath = Mathf.Min(100, Breath + 34 * dt); if (want.Dodge && DodgeWait <= 0 && _roll <= 0 && Spend(38)) { _roll = 0.42f; DodgeWait = 0.9f; _rollDir = want.Move.LengthSquared() > 0.01f ? want.Move.Normalized() : Aim; _swing = -1; Puppet.PlayOver(""); Puppet.Play("roll", 2.1f, false, true); Sfx.Play("swish", -4, 0.7f); if (Traits.Static) Game.Shock(At, 2.6f, 22); }

		if (_roll > 0)
		{
			_roll -= dt; Move(_rollDir * 7.6f, dt); Puppet.Twist = 0; Puppet.Rotation = new(0, Snap(Yaw(_rollDir)), 0); Puppet.Tick(dt); Lights(); return;
		}
		if (want.Melee && _swing < 0 && Spend(_combo > 0 && _hit == 1 ? 22 : 13)) Swing();
		if (want.Shoot && _swing < 0 && _cool <= 0 && Reloading <= 0) { if (Loaded[Weapon] > 0) Fire(); else StartReload(); }
		if (want.Reload && Loaded[Weapon] < Gun.Magazine) StartReload();

		var run = want.Run && !want.Shoot && _swing < 0 && want.Move.LengthSquared() > 0.1f && Breath > 1; if (run) { Breath -= 21 * dt; _winded = 0.5f; Game.Noise(At, 5); } _steady = Mathf.MoveToward(_steady, _v.Length() < 0.5f ? 1 : 0, dt * 2.2f);
		var slow = _swing >= 0 ? 0.4f : want.Shoot ? 0.6f : Reloading > 0 ? 0.65f : run ? 1.6f : 1; var target = want.Move.LimitLength(1) * Traits.Speed * slow; _v = _v.Lerp(target, 1 - Mathf.Exp(-16 * dt)); Move(_v, dt); Animate(want.Shoot, dt);
	}

	private void StartReload() { if (Reloading > 0 || (!Gun.Endless && Spare[Weapon] <= 0)) { if (Reloading <= 0) { Game.Hud.Say(Chest, "EMPTY", new(1, 0.4f, 0.3f)); _cool = 0.6f; if (Spare[0] + Loaded[0] > 0) Weapon = 0; } return; } Reloading = Gun.Reload; if (!Sfx.Play(Weapon == 1 ? "reload_shotgun" : "reload_pistol", -4)) Sfx.Play("clank", -12, 1.1f); }

	private void Swing()
	{
		_hit = _combo > 0 ? (_hit + 1) % 3 : 0; _swing = 0; _landed = false; var c = Combo[_hit]; Puppet.PlayOver(c.Clip, c.Speed, false, true); Reloading = 0; Show(HasAxe ? "axe" : "wrench"); _swung = 0.5f; Shove += Aim * (_hit == 2 ? 5 : 3); Sfx.Play("swish", -2, _hit == 2 ? 0.75f : 1);
	}

	private void Animate(bool shooting, float dt)
	{
		if (_swing >= 0)
		{
			var c = Combo[_hit]; var full = Puppet.Length(c.Clip) / c.Speed; _swing += dt;
			if (!_landed && _swing >= full * c.At) { _landed = true; Land(c.Damage, c.Arc); }
			if (_swing >= full * 0.8f) { _swing = -1; _combo = 0.35f; }
		}
		else if (_swung <= 0) Show(Gun.Model);
		var speed = _v.Length(); var aim = Yaw(Aim);
		if (speed > 0.6f)
		{
			var way = Yaw(_v); var diff = Mathf.AngleDifference(way, aim); var back = Mathf.Abs(diff) > 1.8f; if (back) { way += Mathf.Pi; diff = Mathf.AngleDifference(way, aim); }
			_legs = Mathf.LerpAngle(_legs, way, 1 - Mathf.Exp(-18 * dt)); Puppet.Play("run", (back ? -1 : 1) * speed / 4.6f); if ((_step += dt * speed) > 1.15f) { _step = 0; Sfx.Play("step", -13, 1); if (Game.World.Stains.Get(At, 3) > 0.45f) _soles = 9; else if (_soles > 0) { _foot = -_foot; Game.World.Stains.Add(At + _v.Normalized().Orthogonal() * 0.13f * _foot, 0.17f, 3, 0.35f + 0.08f * _soles--); } }
		}
		else { _legs = Mathf.LerpAngle(_legs, aim, 1 - Mathf.Exp(-14 * dt)); Puppet.Play(Gun.Long ? "rifle_idle" : "pistol_ready"); }
		Puppet.Twist = Mathf.Clamp(Mathf.AngleDifference(Snap(_legs), Snap(aim)), -1.9f, 1.9f); Puppet.Rotation = new(0, Snap(_legs), 0);
		if (_swing < 0 && _swung <= 0.25f)
		{
			var kind = Gun.Long ? "rifle" : "pistol"; if (Reloading > 0) Puppet.PlayOver(kind + "_reload", Puppet.Length(kind + "_reload") / Gun.Reload * Traits.Reload, false);
			else if (_cool > Gun.Every - 0.18f) Puppet.PlayOver(kind + "_fire", 1.6f, false); else Puppet.PlayOver(kind + "_aim");
		}
		Puppet.Tick(dt); Lights();
	}
	protected override void Landed(float speed) { Sfx.Play("step", -4, 0.7f); Game.View.Shake(speed * 0.03f); }
	private void Lights()
	{
		_aura.LightEnergy = Game.View.First ? 0.25f : 0.7f; _torch.LightVolumetricFogEnergy = Game.View.First ? 0.7f : 2.2f; _torch.LightCullMask = 1; _torch.Visible = Torch;
		if (Game.View.First) { var side = new Vector2(-Aim.Y, Aim.X) * 0.2f; _torch.Position = new(side.X, 1.4f, side.Y); _torch.Rotation = new(Mathf.Atan(_slope) + 0.03f, Yaw(Aim) + Mathf.Pi, 0); _torch.SpotRange = 20;
			// the eye gets used to what is close, or a wall in front of the nose would be white
			var far = Game.Lab.Cast(At.X, At.Y, Z + 1.6f, Aim.X, Aim.Y, _slope, 9); foreach (var a in Game.Actors) { var to = a.At - At; var d = to.Length(); if (!a.Dead && a is Foe && d < far && to.Dot(Aim) > d * 0.93f && Mathf.Abs(a.Z - Z) < 2) far = Mathf.Max(0, d - a.Radius); }
			_glare = Mathf.Lerp(_glare, Mathf.Clamp(far / 6.5f, 0.13f, 1), 0.12f); _torch.LightEnergy = 13 * _glare; return;
		}
		_torch.LightEnergy = 13; _torch.SpotRange = 14; var free = Mathf.Min(0.6f, Game.Lab.Cast(At.X, At.Y, Z + 1.6f, Aim.X, Aim.Y, 0, 0.7f, true) - 0.1f); _torch.Position = new(Aim.X * free, 1.62f, Aim.Y * free); _torch.Rotation = new(-0.27f, Yaw(Aim) + Mathf.Pi, 0);
	}

	private void Land(float damage, float arc)
	{
		var reach = (HasAxe ? 2.15f : 1.8f) * Traits.Reach; if (HasAxe) { damage *= 1.5f; arc += 0.35f; } var heavy = _hit == 2; if (!Game.View.First) Game.Slash(this, reach, arc, _hit == 1); var any = false;
		foreach (var a in Game.Around(At, reach + 0.6f))
		{
			var d = a.At - At; if (d.Length() - a.Radius > reach || (d.Length() > a.Radius + 0.2f && Mathf.Abs(d.AngleTo(Aim)) > arc)) continue;
			var crit = Game.Dice.Chance(0.1f); a.Hurt(new Hit(damage * Traits.Melee * (crit ? 2 : 1) * Game.Dice.Range(0.9f, 1.1f), (d.Normalized() + Aim).Normalized(), heavy ? 9 : 5, crit, true, true)); any |= a is not Furniture; Game.Bits.Sparks(a.Chest, new(Aim.X, 0.3f, Aim.Y), 8, new(1f, 0.75f, 0.4f));
			if (a is not Furniture && Traits.Leech > 0) Hp = Mathf.Min(MaxHp, Hp + Traits.Leech);
		}
		if (any) { if (!Sfx.Play("wrench_hit", 1, heavy ? 0.85f : 1)) Sfx.Play("hit", 2, heavy ? 0.8f : 1.1f); Game.Freeze(heavy ? 0.09f : 0.045f); Game.View.Shake(heavy ? 0.5f : 0.25f); }
		if (heavy) { var p = At + Aim * 1.2f; Game.Bits.Splinters(Game.On(p, 0.2f), 5, [new(0.3f, 0.32f, 0.34f)], 3); Sfx.Play("clank", -8, 0.6f); }
	}

	private void Fire()
	{
		Loaded[Weapon]--; _cool = Gun.Every; _swung = 0; SinceShot = 0; var first = Game.View.First; Show(Gun.Model); var side = new Vector2(-Aim.Y, Aim.X); var from = At + Aim * 0.75f + side * 0.12f; var muzzle = first ? Game.View.Muzzle : new Vector3(from.X, Z + 1.18f, from.Y); var eye = first ? Eye : new Vector3(from.X, Z + 0.8f, from.Y); // seen from above, shots fly low enough to hit what stands on the floor
		if (Weapon == 2) { Game.Noise(At, 9); Game.Arc(eye, muzzle, Aim, first ? _slope : 0, Gun, Gun.Damage * Traits.Gun, 3 + Traits.Extra); if (!Sfx.Play("arc", -2)) Sfx.Play("overdrive", -9, 2.1f); }
		else
		{
			var wide = 1 + (1 - _steady) * (Weapon == 1 ? 0.35f : 5); _steady *= 0.4f; Game.Noise(At, Weapon == 1 ? 15 : 11); var n = Gun.Pellets + Traits.Extra * (Weapon == 1 ? 2 : 1); for (var i = 0; i < n; i++) { var off = Weapon == 1 ? Game.Dice.Range(-Gun.Spread, Gun.Spread) * wide : (i - (n - 1) / 2f) * 0.09f + Game.Dice.Range(-Gun.Spread, Gun.Spread) * wide; Game.Bullet(eye, muzzle, Aim.Rotated(off), first ? _slope + (Weapon == 1 ? Game.Dice.Range(-Gun.Spread, Gun.Spread) * 0.6f : 0) : 0, Gun, Gun.Damage * Traits.Gun); }
			if (!Sfx.Play(Weapon == 1 ? "shotgun" : "pistol", Weapon == 1 ? 2 : -2)) Sfx.Play("shot", Weapon == 1 ? 1 : -7, Weapon == 1 ? 0.62f : 1.35f);
		}
		Game.Flash(muzzle, Weapon == 2 ? new(0.5f, 0.7f, 1f) : new(1f, 0.7f, 0.35f), Weapon == 1 ? 9 : 5, 6, 0.07f); Game.Bits.Sparks(muzzle, new(Aim.X, 0.1f, Aim.Y), Weapon == 1 ? 14 : 5, new(1f, 0.7f, 0.3f), 9, 8, 0.05f); Shove -= Aim * (Weapon == 1 ? 4 : 0.8f); Game.View.Shake(Weapon == 1 ? 0.42f : 0.14f); if (Loaded[Weapon] == 0) StartReload();
	}

	public override void Hurt(Hit h)
	{
		if (Untouchable || Dead || Game.God && h.Damage >= Hp) return; _safe = 0.4f; base.Hurt(h); Game.View.Hurt = 1; Game.View.Shake(0.55f); if (!Game.View.First) Game.Hud.Say(Chest, $"-{h.Damage:0}", new(1, 0.25f, 0.2f)); Sfx.Play("hit", 3, 0.7f); Game.Hud.Hit(h.Dir); if (!Game.View.First) Game.Bits.Goo(Chest, new(h.Dir.X, 0, h.Dir.Y), 10, true); if (h.Dir != Vector2.Zero) Game.World.Splats.Throw(At, h.Dir, Z + 1.1f, 0.25f, true, 2.5f);
	}
	protected override void Die(Hit h) { Puppet.PlayOver(""); Puppet.Twist = 0; Puppet.Play("death_back", 1, false, true); Sfx.Play("scream_short", 0); Game.Lost(); }
	public void Gain(int xp) { Xp += xp; if (Xp >= Need) { Xp -= Need; Level++; Game.Mutate(); } }
}
