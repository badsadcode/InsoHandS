// A rune circle on the floor. It turns in steps, and it is brighter when somebody feeds it.
shader_type spatial;
render_mode unshaded, blend_add, shadows_disabled, depth_draw_never;
#include "eldritch.gdshaderinc"
instance uniform vec4 tint : source_color = vec4(0.15, 1.0, 0.7, 1.0);
instance uniform float power = 1.0;
instance uniform float size = 4.0; // metres across
float seg(vec2 p, vec2 a, vec2 b) { vec2 d = b - a; return length(p - a - d * clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0)); }
void fragment() {
	vec2 p = (floor(UV * size * 32.0) + 0.5) / (size * 32.0) * 2.0 - 1.0; float r = length(p), px = 2.0 / (size * 32.0); if (r > 1.0) discard;
	float t = floor(TIME * 12.0) / 12.0, ink = 0.0;
	ink = max(ink, step(abs(r - 0.97), px * 1.2)); ink = max(ink, step(abs(r - 0.76), px * 0.8)); ink = max(ink, step(abs(r - 0.36), px * 0.8));
	// letters between the outer rings
	float n = floor(size * 5.0), a = (atan(p.y, p.x) + t * 0.12) / TAU * n; ink = max(ink, rune(vec2((fract(a) - 0.15) / 0.7, (0.94 - r) / 0.15), floor(mod(a, n))));
	// a star with seven points, turning the other way
	float s = 9.0; for (int i = 0; i < 7; i++) { float u = float(i) * TAU / 7.0 - t * 0.2, v = u + TAU * 3.0 / 7.0; s = min(s, seg(p, vec2(cos(u), sin(u)) * 0.76, vec2(cos(v), sin(v)) * 0.76)); } ink = max(ink, step(s, px * 0.8));
	float beat = 0.7 + 0.3 * sin(TIME * 1.9 - r * 5.0);
	ALBEDO = tint.rgb * (ink * 0.75 * beat + 0.02 * (1.0 - r)) * power;
}
