using Godot;
using InsoHandS.Core;
namespace InsoHandS;

/// <summary>The floor plan, one pixel per tile, drawn only where the hero has been. Colour says how high a floor is.</summary>
public sealed class Map
{
	private readonly Lab _lab; private readonly Image _image; private readonly bool[] _seen; private Cell _last = new(-9, -9); public readonly ImageTexture Texture; private readonly Flow _flow; private readonly HashSet<Room> _rooms = [];
	public Map(Lab lab) { _lab = lab; _flow = new(lab); _seen = new bool[lab.Width * lab.Height]; _image = Image.CreateEmpty(lab.Width, lab.Height, false, Image.Format.Rgba8); Texture = ImageTexture.CreateFromImage(_image); }
	public void See(Vector2 at)
	{
		var c = new Cell(Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Y)); if (c == _last) return; _last = c; _flow.Fill(c, 8); var room = _lab.RoomAt(c);
		if (room != null && _rooms.Add(room)) for (var y = room.Y; y < room.Y + room.H; y++) for (var x = room.X; x < room.X + room.W; x++) Show(new(x, y));
		for (var y = -8; y <= 8; y++) for (var x = -8; x <= 8; x++) { var n = c + new Cell(x, y); if (_flow.Steps(n) != Flow.Never && (_lab.RoomAt(n) is not { } r || _rooms.Contains(r))) Show(n); } Texture.Update(_image);
	}
	private void Show(Cell c)
	{
		if (!_lab.Open(c) || _seen[c.Y * _lab.Width + c.X]) return; _seen[c.Y * _lab.Width + c.X] = true; var high = Mathf.Clamp(_lab.Floor(c) / 4, -1, 1); var way = _lab.LiftAt(c) != null || _lab.LadderAt(c) != null || _lab.RampAt(c) != null;
		_image.SetPixel(c.X, c.Y, _lab[c] == Tile.Door ? new(1f, 0.75f, 0.25f) : way ? new(0.85f, 0.9f, 0.9f) : high >= 0 ? new Color(0.3f, 0.42f, 0.46f).Lerp(new(0.6f, 0.78f, 0.7f), high) : new Color(0.3f, 0.42f, 0.46f).Lerp(new(0.26f, 0.2f, 0.5f), -high));
	}
}
