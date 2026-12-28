using Godot;
namespace InsoHandS;

/// <summary>
/// A character from AvatarLab or BadMonsters. All clips are sampled once at twelve pictures a second and shared by everybody of a kind.
/// The low rate is on purpose: it is what makes 3D characters move like drawn sprites.
/// </summary>
public partial class Puppet : Node3D
{
	public const float Fps = 12;
	private sealed record Track(int Bone, Quaternion[]? Turn, Vector3[]? Place, Vector3[]? Size);
	private sealed record Clip(float Length, int Frames, Track[] Tracks);
	private sealed class Bank { public PackedScene Scene = null!; public readonly Dictionary<string, Clip> Clips = []; public bool[] Upper = []; public int Spine; }
	private static readonly Dictionary<string, Bank> Banks = [];
	private static readonly ShaderMaterial Overlay = new() { Shader = GD.Load<Shader>("res://shaders/overlay.gdshader") };

	private Bank _bank = null!; private Clip? _clip, _over; private float _t, _speed = 1, _ot, _ospeed = 1; private bool _loop, _oloop; private int _shown = -1; private float _twistShown;
	public Skeleton3D Skeleton = null!; public readonly List<GeometryInstance3D> Skins = [];
	public string Now { get; private set; } = ""; public string Over { get; private set; } = "";
	/// <summary>turns everything above the hips, in radians: legs run one way, the gun points another</summary>
	public float Twist;
	public bool Done => _clip == null || (!_loop && _t >= _clip.Length);
	public bool OverDone => _over == null || (!_oloop && _ot >= _over.Length);
	/// <summary>0..1 in the clip that is playing</summary>
	public float Part => _clip == null ? 1 : Mathf.Clamp(_t / _clip.Length, 0, 1);

	public static Puppet Create(string path, Color rim)
	{
		var bank = Load(path); var p = new Puppet { _bank = bank }; var model = bank.Scene.Instantiate<Node3D>(); p.AddChild(model);
		foreach (var a in model.FindChildren("*", "AnimationPlayer", true, false)) a.Free();
		p.Skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
		foreach (var m in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
		{
			if (m.Name.ToString().StartsWith("LOD") && m.Name != "LOD0") { m.Free(); continue; } // at this size the closest one is cheap enough
			m.MaterialOverlay = Overlay; m.SetInstanceShaderParameter("rim", rim); m.CustomAabb = m.GetAabb().Grow(1); p.Skins.Add(m);
		}
		return p;
	}

	private static Bank Load(string path)
	{
		if (Banks.TryGetValue(path, out var b)) return b; b = new Bank { Scene = GD.Load<PackedScene>(path) }; var model = b.Scene.Instantiate(); var sk = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0]; var player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
		b.Spine = sk.FindBone("Spine"); b.Upper = new bool[sk.GetBoneCount()]; for (var i = 0; i < b.Upper.Length; i++) b.Upper[i] = i == b.Spine || (sk.GetBoneParent(i) is >= 0 and var up && b.Upper[up]);
		foreach (var name in player.GetAnimationList())
		{
			var a = player.GetAnimation(name); var frames = Math.Max(1, Mathf.CeilToInt((float)a.Length * Fps)); var tracks = new List<Track>();
			for (var t = 0; t < a.GetTrackCount(); t++)
			{
				var bone = sk.FindBone(a.TrackGetPath(t).GetConcatenatedSubNames()); if (bone < 0) continue; double At(int f) => Math.Min(f / Fps, (double)a.Length); var id = t; var all = Enumerable.Range(0, frames);
				if (a.TrackGetType(t) == Animation.TrackType.Rotation3D) tracks.Add(new(bone, all.Select(f => a.RotationTrackInterpolate(id, At(f))).ToArray(), null, null));
				else if (a.TrackGetType(t) == Animation.TrackType.Position3D) tracks.Add(new(bone, null, all.Select(f => a.PositionTrackInterpolate(id, At(f))).ToArray(), null));
				else if (a.TrackGetType(t) == Animation.TrackType.Scale3D) tracks.Add(new(bone, null, null, all.Select(f => a.ScaleTrackInterpolate(id, At(f))).ToArray()));
			}
			b.Clips[name] = new(Math.Max((float)a.Length, 1 / Fps), frames, tracks.ToArray());
		}
		model.Free(); return Banks[path] = b;
	}

	public void Play(string clip, float speed = 1, bool loop = true, bool restart = false)
	{
		_speed = speed; if (clip == Now && !restart) return; Now = clip; _clip = _bank.Clips[clip]; _loop = loop; _t = 0; _shown = -1;
	}
	/// <summary>a second clip for everything above the hips; empty ends it</summary>
	public void PlayOver(string clip, float speed = 1, bool loop = true, bool restart = false)
	{
		_ospeed = speed; if (clip == Over && !restart) return; Over = clip; _over = clip == "" ? null : _bank.Clips[clip]; _oloop = loop; _ot = 0; _shown = -1;
	}
	public bool Has(string clip) => _bank.Clips.ContainsKey(clip);
	public float Length(string clip) => _bank.Clips[clip].Length;

	public void Tick(float dt)
	{
		if (_clip == null) return; _t += dt * _speed; _ot += dt * _ospeed; int f = Frame(_clip, ref _t, _loop), g = _over == null ? 0 : Frame(_over, ref _ot, _oloop), now = f * 1000 + g;
		if (now == _shown && Mathf.Abs(Twist - _twistShown) < 0.03f) return; _shown = now; _twistShown = Twist;
		foreach (var t in _clip.Tracks) if (_over == null || !_bank.Upper[t.Bone]) Set(t, f);
		if (_over != null) foreach (var t in _over.Tracks) if (_bank.Upper[t.Bone]) Set(t, g);
		if (_bank.Spine >= 0 && Twist != 0) { var up = Skeleton.GetBoneGlobalPose(Skeleton.GetBoneParent(_bank.Spine)).Basis.GetRotationQuaternion(); Skeleton.SetBonePoseRotation(_bank.Spine, up.Inverse() * new Quaternion(Vector3.Up, Twist) * up * Skeleton.GetBonePoseRotation(_bank.Spine)); }
	}
	private static int Frame(Clip c, ref float t, bool loop) { if (loop) t = Mathf.PosMod(t, c.Length); return Math.Clamp((int)(t * Fps), 0, c.Frames - 1); }
	private void Set(Track t, int f) { if (t.Turn != null) Skeleton.SetBonePoseRotation(t.Bone, t.Turn[f]); else if (t.Place != null) Skeleton.SetBonePosePosition(t.Bone, t.Place[f]); else Skeleton.SetBonePoseScale(t.Bone, t.Size![f]); }

	public Node3D Hold(string bone) { var b = new BoneAttachment3D { BoneName = bone }; Skeleton.AddChild(b); return b; }
}
