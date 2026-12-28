namespace InsoHandS.Core;

/// <summary>SplitMix64. Our own, so that a seed gives the same laboratory on every .NET version.</summary>
public sealed class Rng(ulong seed)
{
	private ulong _s = seed;
	public ulong Bits()
	{
		var z = _s += 0x9E3779B97F4A7C15UL;
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		return z ^ (z >> 31);
	}
	/// <summary>0 up to, but not including, 1</summary>
	public float Unit() => (Bits() >> 40) / (float)(1 << 24);
	public float Range(float a, float b) => a + (b - a) * Unit();
	/// <summary>a up to and including b</summary>
	public int Int(int a, int b) => a + (int)(Bits() % (ulong)(b - a + 1));
	public bool Chance(float p) => Unit() < p;
	public T Pick<T>(IReadOnlyList<T> list) => list[Int(0, list.Count - 1)];
	public void Shuffle<T>(IList<T> list) { for (var i = list.Count - 1; i > 0; i--) { var j = Int(0, i); (list[i], list[j]) = (list[j], list[i]); } }
}
