using Godot;
using InsoHandS.Core;
namespace InsoHandS;

public readonly record struct Hit(float Damage, Vector2 Dir, float Force = 0, bool Crit = false, bool ByHero = true, bool Melee = false);

/// <summary>Everything that has a place and can be hurt. Places are 2D (x east, y south, metres), and Z is how high the feet are: rooms lie on different levels, but never above each other.</summary>
public abstract partial class Actor : Node3D
{
	public Game Game = null!; public Vector2 At, Shove; public float Radius = 0.35f, Hp = 1, MaxHp = 1, Tall = 1.6f; public bool Dead, Solid = true;
	protected readonly List<GeometryInstance3D> Skins = []; private float _flash, _flashShown;
	/// <summary>height of the feet</summary>
	public float Z; private float _fall; public bool Climbing { get; private set; }
	public Vector3 Foot => new(At.X, Z, At.Y); public Vector3 Chest => new(At.X, Z + Tall * 0.6f, At.Y);
	/// <summary>how far it is to somebody; a floor in between counts double</summary>
	public float Off(Actor o) => At.DistanceTo(o.At) + Mathf.Max(0, Mathf.Abs(Z - o.Z) - 1) * 2;
	public bool Eyes(Actor o, bool overGear = false) => Game.Lab.Sees(At.X, At.Y, Z + Mathf.Min(Tall, 1.9f) * 0.85f, o.At.X, o.At.Y, o.Z + 1.2f, overGear);
	public Cell Cell => new(Mathf.FloorToInt(At.X), Mathf.FloorToInt(At.Y));

	/// <summary>how white a hit makes it; less for giants, or the whole screen blinks</summary>
	protected virtual float Blink => 0.8f;
	/// <summary>below the floor or between two places: nothing can hit it</summary>
	public virtual bool Buried => false;
	/// <summary>others are pushed aside by it, never the other way round</summary>
	public virtual bool Rooted => false;
	/// <summary>called when it is in the scene and `At` is known</summary>
	public virtual void Begin() { }
	public virtual void Tick(float dt)
	{
		_flash = Mathf.Max(0, _flash - dt * 10); var show = _flash > 0.3f ? Blink : 0f; if (show != _flashShown) { _flashShown = show; foreach (var s in Skins) s.SetInstanceShaderParameter("flash", show); }
	}
	public virtual void Hurt(Hit h) { if (Dead) return; Hp -= h.Damage; _flash = 1; Shove += h.Dir * h.Force; if (Hp <= 0) { Dead = true; Die(h); } }
	protected abstract void Die(Hit h);

	/// <summary>Walks, slides along walls, climbs a ladder by walking against it, falls off edges, and lets shoves run out.</summary>
	protected void Move(Vector2 velocity, float dt)
	{
		var step = (velocity + Shove) * dt; Shove *= Mathf.Exp(-9 * dt); var n = Mathf.CeilToInt(step.Length() / 0.2f);
		for (var i = 0; i < n; i++) { var p = At + step / n; var (x, y) = Game.Lab.Push(p.X, p.Y, Z, Radius); At = new(x, y); }
		Climbing = Game.Lab.LadderAt(Cell) is { } up && velocity.Dot(new Vector2(up.X, up.Y)) > velocity.Length() * 0.4f && Z < Game.Lab.Floor(Cell + up); if (Climbing) { Z += 2.3f * dt; _fall = 0; } else Settle(dt);
		Position = new(At.X, Z, At.Y);
	}
	private void Settle(float dt)
	{
		var g = Game.Lab.Ground(At.X, At.Y); if (Z <= g) { Z = Mathf.Max(g - 0.6f, Mathf.MoveToward(Z, g, 8 * dt)); _fall = 0; return; } // up a step
		if (_fall == 0 && Z - g < 0.4f) { Z = Mathf.MoveToward(Z, g, 8 * dt); return; } // down a step
		_fall = Mathf.Min(_fall + 20 * dt, Game.Lab.LadderAt(Cell) != null ? 3.2f : 14); Z -= _fall * dt; if (Z <= g) { Z = g; if (_fall > 5) Landed(_fall); _fall = 0; }
	}
	protected virtual void Landed(float speed) { }
	public static float Yaw(Vector2 d) => Mathf.Atan2(d.X, d.Y);
	/// <summary>Sprites have sixteen directions.</summary>
	public static float Snap(float yaw) => Mathf.Round(yaw / (Mathf.Tau / 16)) * (Mathf.Tau / 16);
	public static Vector2 Dir(float yaw) => new(Mathf.Sin(yaw), Mathf.Cos(yaw));
}

/// <summary>Furniture. Breaks, and some of it does so loudly.</summary>
public partial class Furniture : Actor
{
	public Gear Gear = null!; public Node3D? Gun;
	public override void Begin()
	{
		At = new(Gear.At.X + Gear.W / 2f, Gear.At.Y + Gear.H / 2f); Position = Foot; Rotation = new(0, Yaw(new(Gear.Facing.X, Gear.Facing.Y)), 0); Radius = Mathf.Max(Gear.W, Gear.H) / 2f; Tall = LabKit.Height(Gear.Kind); Solid = false;
		Hp = MaxHp = Gear.Kind switch { GearKind.Tank => 60, GearKind.Idol => 90, GearKind.ServerRack or GearKind.Freezer or GearKind.Island => 45, GearKind.Barrel or GearKind.GasCylinder => 12, GearKind.Container or GearKind.Core => 1e9f, _ => 26 };
		var m = new MeshInstance3D { Mesh = LabKit.Get(Gear.Kind, Gear.Seed) }; AddChild(m); Skins.Add(m); if (Gear.Kind == GearKind.LabCart) AddChild(Gun = Game.Model(Gear.Seed % 2 == 0 ? "smg" : "revolver", 1.5f, new(0, 0.93f, 0), new(0, 0.6f, Mathf.Pi / 2)));
		var shine = Gear.Kind switch { GearKind.Tank => (Eldritch.Glow, 0.9f, 1.5f), GearKind.Desk => (new Color(0.35f, 0.75f, 1f), 0.6f, 1.2f), GearKind.Idol => (Eldritch.Glow, 0.5f, 1.2f), GearKind.Freezer => (new Color(0.5f, 0.8f, 1f), 0.4f, 1.2f), _ => (Colors.Black, 0f, 0f) };
		if (shine.Item2 > 0) AddChild(new OmniLight3D { LightColor = shine.Item1, LightEnergy = shine.Item2, OmniRange = 2.4f, OmniAttenuation = 1.4f, Position = new(0, shine.Item3, 0.9f), LightVolumetricFogEnergy = 0.6f, LightSpecular = 0.2f, DistanceFadeEnabled = true, DistanceFadeBegin = 42, DistanceFadeLength = 6 });
		foreach (var t in Gear.Tiles) Game.GearAt[t] = this;
	}
	protected override void Die(Hit h)
	{
		Game.Clear(Gear);
		Game.Bits.Splinters(Chest, Gear.Kind == GearKind.Tank ? 40 : 14 + 8 * Gear.W * Gear.H, LabKit.Bits(Gear.Kind)); Sfx.Play("clank", -6, 0.9f);
		switch (Gear.Kind)
		{
			case GearKind.GasCylinder: Game.After(0.1f, () => Game.Blast(At, 2.9f, 70, false)); break;
			case GearKind.Barrel: Game.Gas(At); Game.World.Stains.Add(At, 1.8f, 1, 1); Sfx.Play("goo", 0, 0.8f); break;
			case GearKind.Tank: Game.World.Stains.Add(At, 2.6f, 1, 1); Game.Bits.Goo(Chest, Vector3.Zero, 40); Sfx.Play("goo", 2, 0.7f); if (Game.Dice.Chance(0.4f)) Game.Spawn(Game.Dice.Chance(0.5f) ? new DeepOne() : new Infected(), At, true); break;
			case GearKind.Idol: Game.Hero.Scare(-0.35f); Game.Hud.Say(Chest, "SILENCE", Eldritch.Glow, true); Game.Flash(Chest, Eldritch.Glow, 4, 8, 0.4f); Sfx.Play("scream", -10, 0.3f); for (var i = 0; i < 5; i++) Game.Drop(PickupKind.Sample, At); break;
			case GearKind.ServerRack: Game.Bits.Sparks(Chest, Vector3.Up, 24, new(0.4f, 0.8f, 1f)); break;
			case GearKind.LabCart: Game.Drop(PickupKind.Ammo, At); break;
			case GearKind.GunRack: Game.Drop(PickupKind.Ammo, At); if (Game.Dice.Chance(0.5f)) Game.Drop(PickupKind.Ammo, At); break;
			case GearKind.Freezer or GearKind.Shelf or GearKind.Crate: if (Game.Dice.Chance(0.16f)) Game.Drop(PickupKind.Health, At); break;
		}
		QueueFree();
	}
}
