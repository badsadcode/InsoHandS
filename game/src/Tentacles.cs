using Godot;
namespace InsoHandS;

/// <summary>One tentacle to look at. The bending happens in tentacle.gdshader; here one only says where the middle and the tip are.</summary>
public static class Tentacles
{
	private static readonly CylinderMesh Tube = new() { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 7, Rings = 13, CapBottom = false, Material = Skin };
	private static ShaderMaterial Skin { get { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/tentacle.gdshader") }; m.SetShaderParameter("skin", Art.Tex("tentacle_skin_color")); return m; } }

	public static MeshInstance3D Create(Vector3 at, float thick, float wave = 0.2f)
	{
		var m = new MeshInstance3D { Mesh = Tube, Position = at, CustomAabb = new Aabb(new(-4, -1, -4), new(8, 6, 8)) }; m.SetInstanceShaderParameter("thick", thick); m.SetInstanceShaderParameter("wave", wave); return m;
	}
	/// <summary>both points are counted from the foot</summary>
	public static void Pose(GeometryInstance3D m, Vector3 bend, Vector3 tip) { m.SetInstanceShaderParameter("bend", bend); m.SetInstanceShaderParameter("tip", tip); }

	/// <summary>one that only stands there and sways</summary>
	public static MeshInstance3D Weed(Vector3 at, float tall, Core.Rng rng)
	{
		var m = Create(at, 0.05f + tall * 0.055f, 0.12f + tall * 0.12f); var d = Vector2.Right.Rotated(rng.Range(0, 6.28f)) * tall * 0.45f; Pose(m, new(-d.X * 0.3f, tall * 0.8f, -d.Y * 0.3f), new(d.X, tall, d.Y)); return m;
	}
}

/// <summary>Lies under the floor until somebody walks by. Cannot leave, does not need to.</summary>
public partial class Tentacle : Foe
{
	private enum S { Hidden, Rise, Sway, Wind, Lash, Rest, Sink } private S _s; private float _t, _rest = 1; private Vector2 _to; private Vector3 _tip, _bend; private MeshInstance3D _m = null!; private const float Reach = 3.3f, High = 2.5f;
	public override bool Buried => _s == S.Hidden; public override bool Rooted => true; protected override float Sight => 3.6f;
	public override void Begin()
	{
		MaxHp = Hp = 70 * Game.Tough; Radius = 0.34f; Tall = 1.8f; Worth = 3; Solid = false; Position = Foot; _m = Tentacles.Create(Vector3.Zero, 0.27f, 0.16f); AddChild(_m); Skins.Add(_m); _m.Visible = false; Game.World.Stains.Add(At, 1.5f, 0, 1);
	}
	protected override void Woken() { _s = S.Rise; _t = 0; Solid = _m.Visible = true; if (!Sfx.Play("tentacle_burst")) Sfx.Play("goo", -2, 0.6f); Game.View.Shake(0.25f); Game.World.Marks.Floor("cracks", Game.Dice.Int(0, 3), Foot, Vector2.One * 1.5f, Game.Dice.Range(0, 6), false); Game.Bits.Goo(Position, Vector3.Up, 20); Game.Bits.Splinters(Position + Vector3.Up * 0.2f, 8, [new(0.3f, 0.32f, 0.34f)], 4); }
	public override void Tick(float dt)
	{
		base.Tick(dt); if (Dead) return; Shove = Vector2.Zero; _t += dt; if (_s == S.Hidden) return; _rest -= dt; var to = Toward; var d = new Vector3(to.X, 0, to.Y); var quick = 6f; Vector3 bend = new(0, 1.7f, 0), tip = d * 0.7f + Vector3.Up * High;
		switch (_s)
		{
			case S.Rise: quick = 9; if (_t > 0.5f) Go(S.Sway); break;
			case S.Sway: bend = d * -0.55f + Vector3.Up * 1.9f; tip = d * 0.85f + Vector3.Up * 1.9f; if (Hero.Dead) break; if (Far < Reach && _rest < 0) { _to = Hero.At; Go(S.Wind); Game.Warn(_to, 0.95f, 0.85f); } else if (Far > 8) Go(S.Sink); break;
			case S.Wind: var w = Ahead; bend = w * -0.5f + Vector3.Up * 2; tip = w * -1.7f + Vector3.Up * 2.8f; if (_t > 0.85f) { Go(S.Lash); Land(); } break;
			case S.Lash: quick = 40; bend = Ahead * (_to.DistanceTo(At) * 0.5f) + Vector3.Up * 1.2f; tip = Game.On(_to, 0.12f) - Foot; if (_t > 0.4f) { Go(S.Rest); _rest = Game.Dice.Range(1.6f, 2.8f); } break;
			case S.Rest: quick = 3; if (_t > 0.35f) Go(S.Sway); break;
			case S.Sink: bend = Vector3.Down * 0.6f; tip = Vector3.Down * 1.2f; quick = 4; if (_t > 1) { Awake = Solid = _m.Visible = false; Hp = Mathf.Min(MaxHp, Hp + 20); _s = S.Hidden; } break;
		}
		var k = 1 - Mathf.Exp(-quick * dt); _tip = _tip.Lerp(tip, k); _bend = _bend.Lerp(bend, k); Tentacles.Pose(_m, _bend, _tip);
	}
	private Vector3 Ahead { get { var d = (_to - At).Normalized(); return new(d.X, 0, d.Y); } }
	private void Go(S s) { _s = s; _t = 0; }
	private void Land() => Game.After(0.07f, () => { if (Dead) return; Game.Smash(_to, 0.95f, 22 * Game.Mean, this); Game.View.Shake(0.3f); if (!Sfx.Play("tentacle_slap")) Sfx.Play("hit", -4, 0.6f); Game.Bits.Goo(Game.On(_to, 0.1f), Vector3.Up, 8); });
	public override void Hurt(Hit h) { if (!Buried) base.Hurt(h with { Force = 0 }); }
	protected override void Die(Hit h) { base.Die(h); Game.World.Stains.Add(At, 1.7f, 0, -0.8f); Sfx.Play("die", -6, 0.6f); Game.Wither(Foot, 0.27f, _bend, _tip); QueueFree(); }
}
