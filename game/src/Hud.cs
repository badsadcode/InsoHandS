using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>Drawn in the same big pixels as the world, with a font of its own (5 by 7, capitals only).</summary>
public partial class Hud : Control
{
	// five columns for each character from space to Z, lowest bit on top
	private const string Glyphs = "0000000000 00005F0000 0007000700 147F147F14 242A7F2A12 2313086462 3649552250 0005030000 001C224100 0041221C00 082A1C2A08 08083E0808 0050300000 0808080808 0060600000 2010080402 " +
		"3E5149453E 00427F4000 4261514946 2141454B31 1814127F10 2745454539 3C4A494930 0171090503 3649494936 064949291E 0036360000 0056360000 0008142241 1414141414 4122140800 0201510906 324979413E " +
		"7E1111117E 7F49494936 3E41414122 7F4141221C 7F49494941 7F09090101 3E41415132 7F0808087F 00417F4100 2040413F01 7F08142241 7F40404040 7F0204027F 7F0408107F 3E4141413E 7F09090906 3E4151215E 7F09192946 4649494931 01017F0101 3F4040403F 1F2040201F 7F2018207F 6314081463 0304780403 6151494543";
	public static readonly Texture2D Font = MakeFont();
	public Game Game = null!; private sealed class Word { public Vector3 At; public string Text = ""; public Color C; public float Age; public bool Big; }
	private readonly List<Word> _words = []; private string _banner = "", _sub = ""; private float _bannerAge = 9, _shownHp = 100; private Vector2 _screen;
	private static readonly Color Acid = new(0.3f, 1f, 0.72f), Ink = new(0.03f, 0.04f, 0.06f, 0.82f), Pale = new(0.85f, 0.92f, 0.92f), Dim = new(0.45f, 0.55f, 0.58f), Blood = new(0.95f, 0.22f, 0.2f), Gold = new(1f, 0.75f, 0.25f);

	private static Texture2D MakeFont()
	{
		var g = Glyphs.Split(' '); var im = Image.CreateEmpty(g.Length * 6, 8, false, Image.Format.Rgba8); for (var i = 0; i < g.Length; i++) for (var x = 0; x < 5; x++) { var bits = Convert.ToInt32(g[i].Substring(x * 2, 2), 16); for (var y = 0; y < 7; y++) if ((bits >> y & 1) != 0) im.SetPixel(i * 6 + x, y, Colors.White); }
		return ImageTexture.CreateFromImage(im);
	}
	public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; }
	public void Say(Vector3 at, string text, Color c, bool big = false) { if (_words.Count > 60) _words.RemoveAt(0); _words.Add(new() { At = at + new Vector3(GD.Randf() * 0.6f - 0.3f, 0.6f + GD.Randf() * 0.3f, 0), Text = text, C = c, Big = big }); }
	public void Banner(string text, string sub = "") { _banner = text; _sub = sub; _bannerAge = 0; }

	public void Tick(float dt)
	{
		Scale = Vector2.One * Game.View.Zoom; _screen = GetViewportRect().Size / Game.View.Zoom; foreach (var w in _words) w.Age += dt; _words.RemoveAll(w => w.Age > 0.8f); _bannerAge += dt; if (Game.Hero != null) _shownHp = Mathf.MoveToward(_shownHp, Game.Hero.Hp, dt * 60); QueueRedraw();
	}

	private void Text(Vector2 at, string s, Color c, int size = 1, int align = 0, bool shadow = true)
	{
		s = s.ToUpperInvariant(); at = at.Floor(); if (align != 0) at.X -= (s.Length * 6 - 1) * size * (align == 1 ? 0.5f : 1); at = at.Floor();
		foreach (var ch in s) { var i = ch - 32; if (i > 0 && i < 59) { var r = new Rect2(i * 6, 0, 5, 7); if (shadow) DrawTextureRectRegion(Font, new(at + Vector2.One * size, new Vector2(5, 7) * size), r, new Color(0, 0, 0, c.A * 0.8f)); DrawTextureRectRegion(Font, new(at, new Vector2(5, 7) * size), r, c); } at.X += 6 * size; }
	}
	private static readonly Dictionary<string, Texture2D> Art = [];
	private static Texture2D Pic(string name) { if (!Art.TryGetValue(name, out var t)) Art[name] = t = GD.Load<Texture2D>($"res://assets/ui/{name}.png"); return t; }
	private new void Draw(string name, float x, float y, Color? c = null) => DrawTexture(Pic(name), new Vector2(x, y).Floor(), c ?? Colors.White);
	/// <summary>one picture out of a row of `n`</summary>
	private void Frame(string name, float x, float y, int i, int n, Color? c = null) { var t = Pic(name); var size = new Vector2(t.GetWidth() / n, t.GetHeight()); DrawTextureRectRegion(t, new(new Vector2(x, y).Floor(), size), new(new(size.X * i, 0), size), c ?? Colors.White); }
	/// <summary>a frame whose corners (k pixels) keep their size</summary>
	private void Nine(string name, Rect2 r, int k)
	{
		var t = Pic(name); float tw = t.GetWidth(), th = t.GetHeight(); r = new(r.Position.Floor(), r.Size.Floor()); float[] sx = [0, k, tw - k, tw], sy = [0, k, th - k, th], dx = [0, k, r.Size.X - k, r.Size.X], dy = [0, k, r.Size.Y - k, r.Size.Y];
		for (var j = 0; j < 3; j++) for (var i = 0; i < 3; i++) if (dx[i + 1] > dx[i] && dy[j + 1] > dy[j]) DrawTextureRectRegion(t, new(r.Position + new Vector2(dx[i], dy[j]), new(dx[i + 1] - dx[i], dy[j + 1] - dy[j])), new(sx[i], sy[j], sx[i + 1] - sx[i], sy[j + 1] - sy[j]));
	}
	private void Fill(float x, float y, float w, float h, float part, Color c, float ghost = 0) { Box(x, y, w, h, new(0.02f, 0.025f, 0.035f)); if (ghost > part) Box(x, y, w * Mathf.Min(1, ghost), h, new(1, 0.9f, 0.7f, 0.7f)); var full = w * Mathf.Clamp(part, 0, 1); Box(x, y, full, h, c); Box(x, y, full, 1, c.Lightened(0.3f)); }
	private void Box(float x, float y, float w, float h, Color c) => DrawRect(new(Mathf.Floor(x), Mathf.Floor(y), Mathf.Floor(w), Mathf.Floor(h)), c);

	public override void _Draw()
	{
		if (Game.Hero == null) return; float w = _screen.X, h = _screen.Y; var hero = Game.Hero;
		foreach (var o in _words) { if (Game.View.Behind(o.At)) continue; var p = Game.View.ToScreen(o.At) - new Vector2(0, o.Age * 22); Text(p, o.Text, o.C with { A = Mathf.Min(1, (0.8f - o.Age) * 4) }, o.Big ? 2 : 1, 1); }
		if (Game.Mode == Mode.Title) { Title(w, h); return; }

		if (Game.Mode == Mode.Play && _hurt > 0) Pain(w, h);
		// lower left: body. lower right: weapon
		float x = 8, y = h - 58; Fill(x + 34, y + 6, 88, 4, hero.Dread, Violet.Lerp(Blood, Mathf.Max(0, hero.Dread * 2 - 1))); Fill(x + 12, y + 17, 110, 4, hero.Breath / 100, hero.Breath < 38 ? Dim : new(0.5f, 0.8f, 1f)); Fill(x + 12, y + 26, 110, 9, hero.Hp / hero.MaxHp, Blood, _shownHp / hero.MaxHp); Fill(x + 12, y + 40, 110, 3, (float)hero.Xp / hero.Need, Acid);
		Draw("hud_vitals_frame", x, y); Frame("hud_dread_eye", x + 10, y + 2, Mathf.Clamp((int)(hero.Dread * 5.99f), 0, 5), 6); Text(new(x + 15, y + 27), $"{Mathf.Max(0, Mathf.CeilToInt(hero.Hp))}", Pale); Text(new(x + 142, y + 38), $"STRAIN {hero.Level}", Acid);
		Frame("icon_torch", x + 141, y + 18, hero.Torch ? 0 : 1, 2); Frame("icon_noise", x + 156, y + 18, hero.SinceShot < 0.7f ? 2 : hero.Velocity.Length() > hero.Traits.Speed * 1.2f ? 1 : 0, 3);
		x = w - 128; y = h - 52; var gun = hero.Gun; var swings = hero.SwingPart >= 0; Draw("hud_weapon_frame", x, y); Text(new(x + 8, y + 7), swings ? hero.HasAxe ? "FIRE AXE" : "WRENCH" : gun.Name, Pale); Draw(swings ? hero.HasAxe ? "weapon_axe" : "weapon_wrench" : "weapon_" + gun.Model, x + 10, y + 21);
		if (hero.Reloading > 0) { Text(new(x + 80, y + 20), "LOAD", Gold, 1); Fill(x + 80, y + 31, 32, 2, hero.ReloadPart, Gold); } else { Text(new(x + 79, y + 18), $"{hero.Loaded[hero.Weapon]}", hero.Loaded[hero.Weapon] == 0 ? Blood : Pale, 2); Text(new(x + 80, y + 34), gun.Endless ? "" : $"+{hero.Spare[hero.Weapon]}", Dim); Draw("ammo_" + gun.Model, x + 107, y + 20); }
		for (var i = 0; i < 3; i++) if (hero.Has[i]) Text(new(x + 88 + i * 10, y - 10), $"{i + 1}", i == hero.Weapon ? Gold : Dim);
		var wide = Game.Task.Length * 6 + 15; Nine("hud_task_frame", new(8, 8, wide, 16), 6); Text(new(16, 13), Game.Task, Gold); Text(new(12, 28), $"SUBLEVEL {Game.Depth}   KILLS {hero.Kills}", Dim); if (!BigMap) Plan(new(w - 80, 8, 72, 56), 2);

		if (Game.Boss is { Dead: false } b) { Fill(w / 2 - 110, h - 62, 220, 6, b.Hp / b.MaxHp, new(0.85f, 0.15f, 0.4f)); Draw("hud_boss_frame", w / 2 - 122, h - 72); Text(new(w / 2, h - 84), b.Title, new(1f, 0.5f, 0.6f), 1, 1); }
		if (Game.Goal is { } goal && Game.Mode == Mode.Play)
		{
			var spot = Game.On(goal, 1.4f); var behind = Game.View.Behind(spot); var p = Game.View.ToScreen(spot); var mid = new Vector2(w, h) / 2; var far = Mathf.RoundToInt(goal.DistanceTo(hero.At)); if (behind) { p = mid * 2 - p; p.Y = h; }
			if (behind || !new Rect2(20, 34, w - 40, h - 100).HasPoint(p)) { var d = (p - mid).Normalized(); var k = Mathf.Min((w / 2 - 22) / Mathf.Max(0.01f, Mathf.Abs(d.X)), (h / 2 - 72) / Mathf.Max(0.01f, Mathf.Abs(d.Y))); p = mid + d * k; DrawSetTransform(p.Floor(), Mathf.Round(d.Angle() / (Mathf.Pi / 8)) * Mathf.Pi / 8); Draw("hud_goal_arrow", -6, -6); DrawSetTransform(Vector2.Zero); Text(p + new Vector2(0, 9), $"{far} M", Gold with { A = 0.7f }, 1, 1); }
			else if (far > 7) Text(p, $"{far} M", Gold with { A = 0.45f }, 1, 1);
		}
		if (BigMap && Game.Mode == Mode.Play) { var size = new Vector2(Mathf.Min(w - 60, Game.Lab.Width * 3), Mathf.Min(h - 130, Game.Lab.Height * 3)); Plan(new((new Vector2(w, h - 40) - size) / 2, size), 3); }
		if (Game.Hint != "") Text(new(w / 2, h * 0.66f), Game.Hint, Gold, 1, 1);
		if (_bannerAge < 2.6f) { var a = Mathf.Min(1, Mathf.Min(_bannerAge * 5, (2.6f - _bannerAge) * 2)); Text(new(w / 2, h * 0.2f), _banner, Pale with { A = a }, 2, 1); Text(new(w / 2, h * 0.2f + 20), _sub, Acid with { A = a }, 1, 1); }

		if (Game.Mode == Mode.Cards) Cards(w, h);
		if (Game.Mode == Mode.Pause) Pause(w, h);
		if (Game.Mode == Mode.Over) { Box(0, 0, w, h, new(0.08f, 0, 0.01f, 0.45f)); DrawTextureRect(Pic("death_overlay"), new(0, 0, w, h), false); Text(new(w / 2, h / 2 - 36), "YOU HAVE SEEN ENOUGH", Blood, 3, 1); Draw("divider", w / 2 - 80, h / 2 - 8); Text(new(w / 2, h / 2 + 8), $"SUBLEVEL {Game.Depth}   KILLS {hero.Kills}   STRAIN {hero.Level}", Pale, 1, 1); Text(new(w / 2, h / 2 + 24), "R  WAKE UP SOMEWHERE ELSE", Gold, 1, 1); }
		if (Game.Mode is Mode.Play) Cross(w, h); else if (Game.Mode != Mode.Over) Cursor();
	}
	public bool BigMap; private float _hurt; private float _from; private static readonly Color Violet = new(0.55f, 0.3f, 1f);
	/// <summary>remembers which side a blow came from; `dir` is where it pushes</summary>
	public void Hit(Vector2 dir) { if (dir == Vector2.Zero) return; _hurt = 1; _from = Actor.Yaw(-dir); }
	private void Pain(float w, float h)
	{
		_hurt -= (float)GetProcessDeltaTime() * 1.2f; if (!Game.View.First) return; var a = -Mathf.AngleDifference(Game.View.Yaw, _from) - Mathf.Pi / 2; // up is ahead
		for (var i = -3; i <= 3; i++) { var d = Vector2.Right.Rotated(a + i * 0.09f); var p = new Vector2(w, h) / 2 + d * 52; Box(p.X - 1, p.Y - 1, 3, 3, Blood with { A = Mathf.Max(0, _hurt) * (1 - Mathf.Abs(i) * 0.2f) }); }
	}
	/// <summary>the part of the floor plan round the hero; `k` pixels per tile</summary>
	private void Plan(Rect2 r, int k)
	{
		r = new(r.Position.Floor(), r.Size.Floor()); Nine("panel", r.Grow(4), 12); Box(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, new(0.015f, 0.02f, 0.03f, 0.9f)); var me = Game.Hero.At; var from = (me - r.Size / k / 2).Floor(); var all = new Rect2(0, 0, Game.Lab.Width, Game.Lab.Height); var part = new Rect2(from, r.Size / k).Intersection(all); if (part.Size.X <= 0) return;
		DrawTextureRectRegion(Game.Map.Texture, new(r.Position + (part.Position - from) * k, part.Size * k), part, new(1, 1, 1, 0.8f)); Vector2 On(Vector2 p) => (r.Position + (p - from) * k).Floor(); if (Game.Goal is { } g) { var p = On(g).Clamp(r.Position + Vector2.One * 2, r.End - Vector2.One * 3); Box(p.X - 1, p.Y - 1, 3, 3, Gold); }
		var a = Game.View.First ? Actor.Dir(Game.View.Yaw) : Game.Hero.Aim; for (var i = 1; i < 5; i++) { var p = On(me) + a * i; Box(p.X, p.Y, 1, 1, Acid); } Box(On(me).X - 1, On(me).Y - 1, 3, 3, Pale);
	}

	// ---- pause menu ---------------------------------------------------------------------------------------

	private Rect2 Board => new(_screen.X / 2 - 110, _screen.Y / 2 - 106, 220, 221); private Rect2 Track(int i) => new(Board.Position + new Vector2(96, 48 + i * 20), new(100, 8)); private Rect2 Tick(int i) => new(Board.Position + new Vector2(20, 90 + i * 17), new(180, 13)); private Rect2 Push(int i) => new(Board.Position + new Vector2(20 + i * 93, 189), new(87, 20));
	private void Pause(float w, float h)
	{
		Box(0, 0, w, h, new(0, 0, 0, 0.55f)); DrawTextureRect(Pic("pause_overlay"), new(0, 0, w, h), false); var b = Board; Nine("panel", b, 12); var m = Mouse; Text(new(w / 2, b.Position.Y + 14), "PAUSED", Pale, 2, 1); Draw("divider", w / 2 - 80, b.Position.Y + 34);
		foreach (var (i, name, part) in ((int, string, float)[])[(0, "VOLUME", Sfx.Volume / 10f), (1, "MOUSE", (Game.View.Speed - 1) / 19f)]) { var t = Track(i); Text(new(b.Position.X + 20, t.Position.Y), name, Pale); Nine("slider_track", t, 4); Draw("slider_knob", t.Position.X + part * (t.Size.X - 9), t.Position.Y - 3); }
		foreach (var (i, name, on) in ((int, string, bool)[])[(0, "FIRST PERSON (V)", Game.View.First), (1, "FULL SCREEN (F11)", GetWindow().Mode == Window.ModeEnum.Fullscreen), (2, "PIXEL PALETTE (F2)", Game.View.Retro), (3, "BIG MAP (M)", BigMap), (4, "DEPTH FROM ABOVE (P)", Game.View.Deep)]) { var t = Tick(i); Frame("checkbox", t.Position.X, t.Position.Y, on ? 1 : 0, 2); Text(t.Position + new Vector2(18, 2), name, t.HasPoint(m) ? Acid : Pale); }
		foreach (var (i, name) in ((int, string)[])[(0, "GO ON (ESC)"), (1, "QUIT (Q)")]) { var t = Push(i); var over = t.HasPoint(m); Nine(over ? Input.IsMouseButtonPressed(MouseButton.Left) ? "button_pressed" : "button_hover" : "button_normal", t, 7); Text(new(t.GetCenter().X + 2, t.Position.Y + 7), name, over ? Acid : Pale, 1, 1); }
	}
	/// <summary>a click in the pause menu, or the mouse moving on with the button held</summary>
	public void Menu(Vector2 m, bool held)
	{
		for (var i = 0; i < 2; i++) if (Track(i).Grow(5).HasPoint(m)) { var u = Mathf.Clamp((m.X - Track(i).Position.X - 4) / (Track(i).Size.X - 9), 0, 1); if (i == 0) Sfx.Loud(Mathf.RoundToInt(u * 10)); else Game.View.Speed = 1 + Mathf.RoundToInt(u * 19); Settings.Save(Game); } if (held) return;
		if (Tick(0).HasPoint(m)) Game.Switch(); if (Tick(1).HasPoint(m)) Game.Full(); if (Tick(2).HasPoint(m)) Game.View.Retro = !Game.View.Retro; if (Tick(3).HasPoint(m)) BigMap = !BigMap; if (Tick(4).HasPoint(m)) Game.Bend(); if (Push(0).HasPoint(m)) Game.Mode = Mode.Play; if (Push(1).HasPoint(m)) GetTree().Quit(); Sfx.Play("blip", -12);
	}
	private Vector2 Mouse => (GetViewport().GetMousePosition() / Game.View.Zoom).Floor();
	private void Cursor() => Draw("cursor", Mouse.X, Mouse.Y);
	private void Cross(float w, float h)
	{
		var m = Game.View.First ? (new Vector2(w, h) / 2).Floor() : Mouse; var off = 3 + Mathf.Round((1 - Game.Hero.Steady) * 5) + Mathf.Round(Mathf.Max(0, 0.15f - Game.Hero.SinceShot) * 30);
		for (var i = 0; i < 4; i++) { DrawSetTransform(m + new Vector2(0.5f, 0.5f), i * Mathf.Pi / 2); DrawTexture(Pic("cross_arm"), new(off - 0.5f, -1.5f)); } DrawSetTransform(Vector2.Zero); Draw("cross_dot", m.X - 1, m.Y - 1);
	}

	public Rect2 CardAt(int i) => new(Mathf.Floor(_screen.X / 2) - 199 + i * 136, Mathf.Floor(_screen.Y / 2) - 54, 126, 132);
	private void Cards(float w, float h)
	{
		Box(0, 0, w, h, new(0, 0.02f, 0, 0.62f)); Text(new(w / 2, h / 2 - 96), "SOMETHING ADAPTS YOU", Acid, 2, 1); Text(new(w / 2, h / 2 - 74), "PICK ONE: 1  2  3", Dim, 1, 1); var m = Mouse;
		for (var i = 0; i < Game.Offer.Count; i++)
		{
			var r = CardAt(i); var on = r.HasPoint(m); Draw(on ? "card_hover" : "card_normal", r.Position.X, r.Position.Y); Draw("mut_" + Game.Offer[i].Name.ToLowerInvariant().Replace(' ', '_'), r.Position.X + 47, r.Position.Y + 24); var x = r.Position.X + r.Size.X / 2;
			Text(r.Position + new Vector2(24, 28), $"{i + 1}", Gold, 2); Text(new(x, r.Position.Y + 69), Game.Offer[i].Name, on ? Acid : Pale, 1, 1); var line = r.Position.Y + 84; foreach (var part in Wrap(Game.Offer[i].Text, 16)) { Text(new(x, line), part, Dim, 1, 1); line += 10; }
		}
	}
	private static IEnumerable<string> Wrap(string s, int n) { var line = ""; foreach (var word in s.Split(' ')) { if (line.Length + word.Length + 1 > n && line != "") { yield return line; line = ""; } line += (line == "" ? "" : " ") + word; } yield return line; }

	private void Title(float w, float h)
	{
		var t = Pic("title_background"); var k = Mathf.Max(w / t.GetWidth(), h / t.GetHeight()); DrawTextureRect(t, new((new Vector2(w, h) - t.GetSize() * k) / 2, t.GetSize() * k), false); Text(new(w / 2, h * 0.13f), "INSOHANDS", Acid, 5, 1); Text(new(w / 2, h * 0.13f + 44), "WORKING TITLE. BLAME THE CHAT.", Dim, 1, 1); Text(new(w / 2, h * 0.13f + 60), "GAME IDEA BY MR. INSOMNIAC     MUSIC BY SERENA", Pale, 1, 1); Box(0, h * 0.55f, w, 108, new(0, 0, 0, 0.45f));
		string[] lines = ["WASD  WALK     MOUSE  LOOK     SHIFT  RUN, LOUDLY     SPACE  ROLL", "LEFT MOUSE  WRENCH, THREE HITS MAKE A COMBO", "RIGHT MOUSE  GUN, STAND STILL TO AIM     1 2 3  CHANGE IT     R  RELOAD", "F  TORCH     E  USE     M  MAP     V  VIEW FROM ABOVE     P  ITS PERSPECTIVE     ESC  OPTIONS", "WALK AGAINST A LADDER TO CLIMB IT. LIFTS LEAVE WHEN YOU STEP ON", "SOME OF THE EQUIPMENT IS ONLY PRETENDING. SO IS THE FLOOR"]; for (var i = 0; i < lines.Length; i++) Text(new(w / 2, h * 0.55f + 8 + i * 13), lines[i], i == 5 ? Blood : Pale, 1, 1);
		Text(new(w / 2, h * 0.9f), "CLICK TO ENTER THE LABORATORY", Gold with { A = 0.6f + 0.4f * Mathf.Sin(Time.GetTicksMsec() / 300f) }, 1, 1); Cursor();
	}
}
