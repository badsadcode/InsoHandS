using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>
/// Mr. Insomniac's idea, taken literally: laboratory equipment that comes alive. It is the same model as the harmless one, until it
/// stands up on tentacles. What it does then follows from what it was: a centrifuge jumps, a gas cylinder explodes, a server
/// discharges, and a cart with a gun on it has learned what the gun is for.
/// </summary>
public partial class LivingGear : Foe
{
	public GearKind Kind; public Gear? Gear;
	private enum S { Sleep, Rise, Walk, Wind, Act, Rest } private S _s; private float _t, _lift, _twitch, _shots, _circle = 1; private bool _hit; private Vector2 _from, _to, _v;
	private readonly Node3D _body = new(); private MeshInstance3D _case = null!; private Node3D? _gun; private readonly List<Leg> _legs = []; private readonly List<MeshInstance3D> _eyes = [];
	private static readonly ShaderMaterial Flesh = new() { Shader = GD.Load<Shader>("res://shaders/flesh.gdshader") };
	static LivingGear() => Flesh.SetShaderParameter("skin", Art.Tex("tentacle_skin_color"));
	private static readonly CylinderMesh Limb = new() { BottomRadius = 0.085f, TopRadius = 0.05f, Height = 1, RadialSegments = 5, Rings = 1, Material = Flesh };
	private static readonly SphereMesh Ball = new() { Radius = 0.07f, Height = 0.14f, RadialSegments = 6, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new(1f, 0.7f, 0.1f), EmissionEnabled = true, Emission = new(1f, 0.6f, 0.05f), EmissionEnergyMultiplier = 4 } };
	private sealed class Leg { public MeshInstance3D Upper = null!, Lower = null!; public Vector2 Home, Foot, From, To; public float Step = 1; }
	private float Stand => Kind switch { GearKind.ServerRack => 0.45f, GearKind.LabCart => 0.3f, GearKind.GasCylinder => 0.35f, _ => 0.5f };

	public override void Begin()
	{
		(MaxHp, Radius, Worth, Speed) = Kind switch { GearKind.ServerRack => (150, 0.5f, 6, 1.2f), GearKind.LabCart => (55, 0.42f, 4, 1.9f), GearKind.GasCylinder => (24, 0.33f, 3, 3.6f), _ => (42, 0.4f, 3, 2.3f) }; MaxHp *= Game.Tough; Hp = MaxHp; Tall = LabKit.Height(Kind) + 0.3f;
		var seed = Gear?.Seed ?? (uint)Game.Dice.Bits(); AddChild(_body); _case = new MeshInstance3D { Mesh = LabKit.Get(Kind, seed) }; _body.AddChild(_case); Skins.Add(_case); if (Kind == GearKind.LabCart) _body.AddChild(_gun = Game.Model(seed % 2 == 0 ? "smg" : "revolver", 1.5f, new(0, 0.93f, 0), new(0, 0.6f, Mathf.Pi / 2)));
		if (Gear != null) { Face = Yaw(new(Gear.Facing.X, Gear.Facing.Y)); Solid = false; foreach (var t in Gear.Tiles) Game.GearAt[t] = this; } Position = Foot; _body.Rotation = new(0, Face, 0); _twitch = Game.Dice.Range(1, 7); if (Awake) { _lift = 1; _s = S.Walk; Grow(); }
	}
	protected override float Sight => 3.6f; protected override float Blink => 0.4f;
	protected override void Woken()
	{
		if (Gear != null) { Game.Clear(Gear); Solid = true; } _s = S.Rise; _t = 0; Grow(); if (!Sfx.Play("gear_wakes", -2)) { Sfx.Play("goo", -4, 1.2f); Sfx.Play("clank", -8, 0.8f); } Game.Bits.Goo(Position + Vector3.Up * 0.2f, Vector3.Zero, 14);
	}
	private void Grow()
	{
		_case.SetInstanceShaderParameter("plague", 0.75f); var n = Kind == GearKind.ServerRack ? 6 : Kind == GearKind.LabCart ? 4 : 5;
		for (var i = 0; i < n; i++)
		{
			var a = (i + 0.5f) * Mathf.Tau / n; var l = new Leg { Home = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Radius + 0.38f), Upper = new() { Mesh = Limb }, Lower = new() { Mesh = Limb } }; l.Foot = l.From = l.To = At + l.Home; AddChild(l.Upper); AddChild(l.Lower); l.Upper.TopLevel = l.Lower.TopLevel = true; Skins.Add(l.Upper); Skins.Add(l.Lower); _legs.Add(l);
		}
		var h = LabKit.Height(Kind); for (var i = 0; i < 3; i++) { var e = new MeshInstance3D { Mesh = Ball, Position = new(Game.Dice.Range(-0.24f, 0.24f), h * Game.Dice.Range(0.45f, 0.9f), Kind == GearKind.GasCylinder ? 0.27f : 0.42f), Scale = Vector3.One * Game.Dice.Range(0.8f, 1.6f) }; _body.AddChild(e); _eyes.Add(e); }
	}

	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; _t += dt; _shots -= dt; var want = Vector2.Zero; float shake = 0, high = 0;
		switch (_s)
		{
			case S.Sleep: _twitch -= dt; if (_twitch < 0) { if (_twitch < -0.25f) _twitch = Game.Dice.Range(2.5f, 8); shake = 0.05f; } _case.Position = new(Mathf.Sin(Clock * 60) * shake, 0, 0); return; // the only thing that gives it away
			case S.Rise: _lift = Mathf.Min(1, _t / 0.55f); shake = 0.06f * (1 - _lift); if (_t > 0.7f) { _s = S.Walk; _t = 0; } break;
			case S.Walk:
				if (Hero.Dead) break; var w = Way(); Turn(Toward, dt, 7); want = w * Speed;
				switch (Kind)
				{
					case GearKind.Centrifuge: if (Far < 4.4f && _t > 0.5f && Clear(Hero.At)) Go(S.Wind); break;
					case GearKind.GasCylinder: if (Far < 1.7f) { Go(S.Wind); Sfx.Play("blip", -2, 1.5f); Game.Warn(At, 2.6f, 0.95f, this); } break;
					case GearKind.ServerRack: if (Far < 8 && _t > 4 && Eyes(Hero)) { Go(S.Wind); Sfx.Play("overdrive", -14, 1.4f); } break;
					case GearKind.LabCart: var sees = Far < 9 && Clear(Hero.At); if (sees) { if (Game.Dice.Chance(dt * 0.5f)) _circle = -_circle; want = (Toward * (Far > 6.5f ? 1 : Far < 4.2f ? -1 : 0) + Toward.Orthogonal() * _circle * 0.7f) * Speed; if (_t > 2.8f) { Go(S.Wind); Sfx.Play("blip", -6, 0.9f); } } break;
				}
				break;
			case S.Wind:
				Turn(Toward, dt, 10); shake = 0.05f;
				switch (Kind)
				{
					case GearKind.Centrifuge: high = -0.25f * Mathf.Min(1, _t / 0.7f); if (_t > 0.75f) { _from = At; _to = At + (Hero.At - At).LimitLength(5) * 1.05f; Go(S.Act); Sfx.Play("screech", -10, 1.6f); } break;
					case GearKind.GasCylinder: want = Toward * 2f; if (_t > 0.95f) Hurt(new Hit(9999, Vector2.Zero, ByHero: false)); return;
					case GearKind.ServerRack: Game.Bits.Sparks(Chest + Vector3.Up * 0.5f, Vector3.Up, 1, new(0.4f, 0.8f, 1f), 4); if (_t > 1) Go(S.Act); break;
					case GearKind.LabCart: Game.Laser(Muzzle, Hero.Chest, 0.03f); if (_t > 0.9f) { _to = Toward; Go(S.Act); } break;
				}
				break;
			case S.Act:
				switch (Kind)
				{
					case GearKind.Centrifuge: var u = Mathf.Min(1, _t / 0.42f); var goal = _from.Lerp(_to, u); Move((goal - At) / Mathf.Max(dt, 0.001f), dt); high = Mathf.Sin(u * Mathf.Pi) * 1.3f; if (!_hit && u > 0.45f && Far < 0.95f) { _hit = true; Hero.Hurt(new Hit(20 * Game.Mean, Toward, 7, ByHero: false)); } if (u >= 1) { Go(S.Rest); Game.Bits.Sparks(Position + Vector3.Up * 0.1f, Vector3.Zero, 8, new(1f, 0.7f, 0.3f)); Sfx.Play("clank", -12, 0.8f); } break;
					case GearKind.ServerRack: for (var i = -1; i <= 1; i++) Game.Shoot(At, Toward.Rotated(i * 0.32f) * 4.6f, 18 * Game.Mean, new(0.3f, 0.75f, 1f), 0.15f); Game.Flash(Chest, new(0.4f, 0.7f, 1f), 6, 7, 0.15f); Sfx.Play("shot", -8, 1.9f); Go(S.Rest); break;
					case GearKind.LabCart: if (_shots <= 0) { _shots = 0.24f; var d = _to.Rotated(Game.Dice.Range(-0.1f, 0.1f)); var m = Muzzle; Game.Shoot(new Vector2(m.X, m.Z), d * 9.5f, 12 * Game.Mean, new(1f, 0.55f, 0.2f), 0.11f); Game.Flash(m, new(1f, 0.6f, 0.3f), 3, 4, 0.05f); Sfx.Play("shot", -13, 1.6f); Shove -= d * 1.5f; } if (_t > 0.55f) Go(S.Rest); break;
				}
				break;
			case S.Rest: if (_t > (Kind == GearKind.Centrifuge ? 1.3f : 0.8f)) { _s = S.Walk; _t = 0; } break;
		}
		_v = _v.Lerp(want, 1 - Mathf.Exp(-8 * dt)); if (!(_s == S.Act && Kind == GearKind.Centrifuge)) Move(_v, dt);
		var beat = Mathf.Floor(Clock * Puppet.Fps) / Puppet.Fps; _body.Position = new(Mathf.Sin(Clock * 70) * shake, _lift * Stand + high + Mathf.Sin(beat * 9) * 0.05f * _lift, 0); _body.Rotation = new(Mathf.Sin(beat * 7) * 0.07f * _lift + _v.Length() * 0.03f, Snap(Face), Mathf.Sin(beat * 8.3f) * 0.08f * _lift);
		if (_gun != null && _lift > 0) { _gun.Position = new(0, 0.93f + 0.3f * _lift, 0.1f); _gun.Rotation = new(0, 0, Mathf.Pi / 2 * (1 - _lift)); }
		if (Kind == GearKind.GasCylinder && _s == S.Wind) _case.SetInstanceShaderParameter("flash", Mathf.PosMod(_t * 9, 1) > 0.5f ? 1f : 0f);
		Walk(dt);
	}
	private Vector3 Muzzle => new Vector3(At.X, Z + 1.5f, At.Y) + new Vector3(Mathf.Sin(Face), 0, Mathf.Cos(Face)) * 0.6f;
	private void Go(S s) { _s = s; _t = 0; _hit = false; }

	/// <summary>Feet stay where they are until the body has gone too far, then step, never two neighbours at once.</summary>
	private void Walk(float dt)
	{
		var air = _s == S.Act && Kind == GearKind.Centrifuge;
		for (var i = 0; i < _legs.Count; i++)
		{
			var l = _legs[i]; var home = At + l.Home + _v * 0.12f; if (air) { l.Foot = At + l.Home * 0.8f; l.Step = 1; }
			else if (l.Step >= 1 && l.Foot.DistanceTo(home) > 0.34f && _legs[(i + 1) % _legs.Count].Step >= 1 && _legs[(i + _legs.Count - 1) % _legs.Count].Step >= 1) { l.Step = 0; l.From = l.Foot; l.To = home + _v * 0.08f; }
			if (l.Step < 1) { l.Step = Mathf.Min(1, l.Step + dt * 9); l.Foot = l.From.Lerp(l.To, l.Step); }
			var foot = new Vector3(l.Foot.X, Z + Mathf.Sin(l.Step * Mathf.Pi) * 0.25f + (air ? _body.Position.Y * 0.8f : 0), l.Foot.Y); var hip = new Vector3(At.X + l.Home.X * 0.35f, Z + _body.Position.Y + 0.12f, At.Y + l.Home.Y * 0.35f); var knee = (hip + foot) / 2 + new Vector3(l.Home.X * 0.35f, 0.42f * _lift, l.Home.Y * 0.35f); Lay(l.Upper, hip, knee, 1.1f); Lay(l.Lower, knee, foot, 0.8f);
		}
	}
	private static void Lay(MeshInstance3D m, Vector3 a, Vector3 b, float thick)
	{
		var d = b - a; var len = Mathf.Max(0.01f, d.Length()); var y = d / len; var x = y.Cross(Mathf.Abs(y.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized(); m.GlobalTransform = new Transform3D(new Basis(x * thick, y * len, x.Cross(y) * thick), (a + b) / 2);
	}

	protected override void Die(Hit h)
	{
		if (!Awake && Gear != null) Game.Clear(Gear);
		base.Die(h); Game.Bits.Splinters(Chest, Kind == GearKind.ServerRack ? 34 : 20, LabKit.Bits(Kind), 6); Sfx.Play("clank", -2, 0.8f); Sfx.Play("die", -9, 1.2f);
		if (Kind == GearKind.GasCylinder) Game.After(h.Damage > 9000 ? 0 : 0.12f, () => Game.Blast(At, 2.6f, 60, h.ByHero, 24)); if (Kind == GearKind.ServerRack) Game.Bits.Sparks(Chest, Vector3.Up, 40, new(0.4f, 0.8f, 1f), 9); QueueFree();
	}
}
