namespace InsoHandS;

/// <summary>What one can catch when a level is full. To add an idea from the chat, add a line.</summary>
public sealed record Mutation(string Name, string Text, Action<Hero> Do, int Most = 5)
{
	public static readonly Mutation[] All =
	[
		new("BONE DENSITY", "+25 HEALTH, AND HEALS", h => { h.MaxHp += 25; h.Hp = h.MaxHp; }),
		new("TWITCH FIBRE", "+10% SPEED", h => h.Traits.Speed *= 1.1f, 3),
		new("HEAVY HANDS", "+30% MELEE DAMAGE", h => h.Traits.Melee += 0.3f),
		new("STEADY GLANDS", "+25% GUN DAMAGE", h => h.Traits.Gun += 0.25f),
		new("HUNGRY KNUCKLES", "MELEE HITS HEAL +2", h => h.Traits.Leech += 2, 3),
		new("VOLATILE BLOOD", "25% OF KILLS EXPLODE", h => h.Traits.Volatile += 0.25f, 3),
		new("EXTRA FINGERS", "RELOAD 40% FASTER", h => h.Traits.Reload += 0.4f, 3),
		new("LONG ARMS", "+20% MELEE REACH", h => h.Traits.Reach += 0.2f, 3),
		new("SPLIT ROUNDS", "GUNS FIRE ONE MORE", h => h.Traits.Extra++, 3),
		new("STATIC SKIN", "DODGING SHOCKS", h => h.Traits.Static = true, 1),
		new("CORROSIVE SWEAT", "HITS POISON", h => h.Traits.Venom++, 3),
		new("SCAVENGER GUT", "+40% LOOT", h => h.Traits.Loot += 0.4f, 3),
	];
}
