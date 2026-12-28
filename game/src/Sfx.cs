using Godot;
namespace InsoHandS;

/// <summary>Sounds by name; `goo` picks one of goo_a, goo_b... Files may be missing (they are not in the repository), then it stays quiet.</summary>
public partial class Sfx : Node
{
	private static readonly Dictionary<string, List<AudioStream>> Bank = []; private static readonly List<AudioStreamPlayer> Voices = []; private static readonly Random Dice = new(); private static readonly Dictionary<string, ulong> Last = [];
	/// <summary>0 is silent, 1 is barely there, 10 is full. Starts at the minimum when run from the editor (Tom is on stream), louder in a released build.</summary>
	public static int Volume { get; private set; } = OS.HasFeature("template") && !OS.GetCmdlineUserArgs().Contains("--bot") ? 6 : 1;
	public static void Loud(int v) { Volume = Math.Clamp(v, 0, 10); AudioServer.SetBusMute(0, Volume == 0); AudioServer.SetBusVolumeDb(0, Mathf.Lerp(-40, 0, (Volume - 1) / 9f)); }
	public override void _Ready()
	{
		Loud(Volume);
		foreach (var f in ResourceLoader.ListDirectory("res://assets/sfx")) if (f.EndsWith(".ogg")) { var name = f[..^4]; var i = name.LastIndexOf('_'); var key = i > 0 && name.Length - i == 2 ? name[..i] : name; if (!Bank.TryGetValue(key, out var list)) Bank[key] = list = []; list.Add(GD.Load<AudioStream>("res://assets/sfx/" + f)); }
		Bank["swish"] = [Swish()]; Bank["blip"] = [Blip()]; Voices.Clear(); for (var i = 0; i < 28; i++) { var p = new AudioStreamPlayer(); AddChild(p); Voices.Add(p); }
		AddChild(new AudioStreamPlayer { Stream = Hum(), VolumeDb = -21, Autoplay = true }); Moods.Clear();
		AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1 }); // many things burst at once
		// music, quietly, under everything else; missing in a fresh clone just like the sounds
		const string music = "res://assets/music/dark_ambient.mp3"; if (ResourceLoader.Exists(music) && GD.Load<AudioStream>(music) is AudioStreamMP3 song) { song.Loop = true; AddChild(new AudioStreamPlayer { Stream = song, VolumeDb = -15, Autoplay = true }); }
		foreach (var name in (string[])["amb_lab", "amb_dread", "amb_nest", "cultist_chant"]) if (Bank.TryGetValue(name, out var l)) { var s = l[Dice.Next(l.Count)]; if (s is AudioStreamOggVorbis o) o.Loop = true; var p = new AudioStreamPlayer { Stream = s, VolumeDb = -60, Autoplay = true }; AddChild(p); Moods[name] = p; }
	}
	private static readonly Dictionary<string, AudioStreamPlayer> Moods = [];
	/// <summary>a loop that is always running, this loud right now: 0..1</summary>
	public static void Mood(string name, float much, float dt)
	{
		if (Moods.TryGetValue(name, out var p)) p.VolumeDb = Mathf.MoveToward(p.VolumeDb, much < 0.02f ? -60 : Mathf.LinearToDb(much), dt * 40);
	}
	/// <summary>false if there is no such sound (yet), so that the caller can fall back on an older one</summary>
	public static bool Play(string name, float db = 0, float pitch = 1)
	{
		if (!Bank.TryGetValue(name, out var list) || Voices.Find(v => !v.Playing) is not { } free) return list != null; var now = Time.GetTicksMsec(); if (Last.TryGetValue(name, out var t) && now - t < 35) return true; Last[name] = now;
		free.Stream = list[Dice.Next(list.Count)]; free.VolumeDb = db; free.PitchScale = pitch * (0.92f + 0.16f * Dice.NextSingle()); free.Play(); return true;
	}
	private static AudioStreamWav Wave(float seconds, Func<float, float> f, bool loop = false)
	{
		const int rate = 22050; var n = (int)(seconds * rate); var d = new byte[n * 2]; for (var i = 0; i < n; i++) { var s = (short)(Math.Clamp(f(i / (float)rate), -1, 1) * 32000); d[i * 2] = (byte)s; d[i * 2 + 1] = (byte)(s >> 8); }
		return new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = d, LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = n };
	}
	private static AudioStreamWav Swish() { var lp = 0f; return Wave(0.22f, t => { var e = Mathf.Sin(Mathf.Pi * t / 0.22f); lp += (Dice.NextSingle() * 2 - 1 - lp) * (0.08f + 0.3f * e); return lp * e * e * 0.9f; }); }
	private static AudioStreamWav Blip() => Wave(0.09f, t => Mathf.Sin(Mathf.Tau * (700 + 3500 * t) * t) * (1 - t / 0.09f) * 0.4f);
	/// <summary>ventilation and transformers; whole numbers of waves in eight seconds, so the loop has no seam</summary>
	private static AudioStreamWav Hum() => Wave(8, t => 0.3f * Mathf.Sin(Mathf.Tau * 50 * t) + 0.2f * Mathf.Sin(Mathf.Tau * 50.25f * t) + 0.12f * Mathf.Sin(Mathf.Tau * 100 * t) * (0.6f + 0.4f * Mathf.Sin(Mathf.Tau * 0.25f * t)) + 0.25f * Mathf.Sin(Mathf.Tau * 37.5f * t) * (0.5f + 0.5f * Mathf.Sin(Mathf.Tau * 0.125f * t)), true);
}
