// Laboratory equipment made by LabKit.cs. COLOR: colour, and in alpha its material (1 paint, 0.75 wood, 0.5 plastic). UV: roughness and metal, or for modes 1 and 5 the place on the face.
// UV2.x: glow, UV2.y: 1 a screen, 2 blinking lights, 3 slow pulse, 4 glowing letters on stone, 5 a door.
shader_type spatial;
#include "eldritch.gdshaderinc"
uniform sampler2D paint : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D steel : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D plastic : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D wood : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D stone : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D stone_glow : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D screens : source_color, filter_nearest, repeat_disable;
uniform sampler2D screens_glow : source_color, filter_nearest, repeat_disable;
uniform sampler2D door : source_color, filter_nearest_mipmap, repeat_disable;
uniform sampler2D door_metal : filter_nearest_mipmap, repeat_disable;
uniform sampler2D door_rough : filter_nearest_mipmap, repeat_disable;
instance uniform float plague : hint_range(0.0, 1.0) = 0.0; // how far the plague has it
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;  // it was hit
varying vec3 o;
varying vec3 on;
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float cell(vec3 p) { vec3 i = floor(p), f = fract(p); float a = 9.0, b = 9.0; for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec3 g = vec3(float(x), float(y), float(z)); float k = hash(i.xy + g.xy + (i.z + g.z) * 7.7); vec3 r = vec3(k, fract(k * 17.1), fract(k * 91.7)); float d = length(g + r - f); if (d < a) { b = a; a = d; } else if (d < b) b = d; } return b - a; }
void vertex() { o = VERTEX; on = NORMAL; }
vec3 skin(vec2 uv, float metal, float kind) { return metal > 0.45 ? texture(steel, uv).rgb / 0.2 : kind > 0.9 ? texture(paint, uv).rgb / 0.42 : kind > 0.65 ? texture(wood, uv).rgb / vec3(0.2, 0.13, 0.08) : texture(plastic, uv).rgb / 0.055; }
void fragment() {
	vec3 p = floor(o * 28.0 + 0.001) / 28.0, col = COLOR.rgb; int mode = int(UV2.y + 0.5); bool face = mode == 1 || mode == 5; float rough = face ? 0.25 : UV.x, metal = face ? 0.0 : UV.y; vec3 glow = col * UV2.x;
	float side = abs(on.x) > 0.5 ? p.z : p.x; vec2 uv = abs(on.y) > 0.6 ? o.xz : vec2(abs(on.x) > 0.5 ? o.z : o.x, -o.y);
	vec3 worn = skin(uv, metal, COLOR.a), bump = vec3(0.0);
	if (UV2.x == 0.0 && !face) {
		col *= clamp(worn, 0.25, 1.6); float here = clamp(worn.g, 0.0, 2.0), near = 1.0 - smoothstep(6.0, 14.0, -VERTEX.z); // relief out of the drawing, where one is close enough to see it
		vec2 slope = vec2(here - clamp(skin(uv + vec2(0.03125, 0.0), metal, COLOR.a).g, 0.0, 2.0), here - clamp(skin(uv + vec2(0.0, 0.03125), metal, COLOR.a).g, 0.0, 2.0)) * 0.55 * near;
		vec3 right = abs(on.y) > 0.6 || abs(on.x) <= 0.5 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 0.0, 1.0), down = abs(on.y) > 0.6 ? vec3(0.0, 0.0, 1.0) : vec3(0.0, -1.0, 0.0); bump = right * slope.x + down * slope.y; rough = clamp(rough + (0.95 - here) * 0.35, 0.08, 1.0);
	}
	if (mode == 1) { float pane = COLOR.b > 0.9 ? 0.0 : COLOR.g > 0.9 ? 1.0 : COLOR.g > 0.5 ? 2.0 : 3.0; if (plague > 0.3) pane = 3.0; vec2 at = vec2((clamp(UV.x, 0.01, 0.99) + pane) / 4.0, UV.y); col = texture(screens, at).rgb * 0.5; vec3 lit = texture(screens_glow, at).rgb; float run = 0.75 + 0.25 * step(0.5, fract(UV.y * 2.0 - TIME * 0.35)); glow = (lit * 1.6 + COLOR.rgb * 0.05) * UV2.x * run * (0.92 + 0.08 * sin(TIME * 31.0)); }
	if (mode == 2) glow *= step(0.4, hash(vec2(floor(side * 14.0) + floor(p.y * 14.0) * 3.0, floor(TIME * 3.0 + hash(vec2(p.y, side)) * 5.0))));
	if (mode == 3) glow *= 0.7 + 0.3 * sin(TIME * 1.7 + p.y * 3.0);
	if (mode == 4) { vec2 at = vec2(uv.x, uv.y * 0.5) + 0.5; col = texture(stone, at).rgb * 0.6; glow = texture(stone_glow, at).rgb * UV2.x * (0.5 + 0.5 * sin(TIME * 1.4 + floor(p.y * 1.5) * 1.1)) * step(abs(on.y), 0.6); rough = 0.4; }
	if (mode == 5) { col = texture(door, UV).rgb * 1.3; metal = texture(door_metal, UV).r * 0.7; rough = max(0.5, texture(door_rough, UV).r); glow = vec3(0.0); }
	if (plague > 0.0) {
		float v = cell(p * 3.2 + 2.0), grown = step(1.0 - plague * 0.62, hash(floor(p.xy * 3.0) + floor(p.z * 3.0) * 5.0) * 0.45 + (1.0 - smoothstep(0.0, 0.3, v)) * 0.6);
		vec3 meat = mix(vec3(0.04, 0.025, 0.09), vec3(0.2, 0.14, 0.36), smoothstep(0.0, 0.5, v)); col = mix(col, meat, grown); rough = mix(rough, 0.2, grown); metal *= 1.0 - grown;
		glow += vec3(0.05, 1.0, 0.65) * (1.0 - smoothstep(0.0, 0.035, v)) * grown * plague * 1.2;
	}
	if (dot(bump, bump) > 0.0) NORMAL = normalize(NORMAL + (VIEW_MATRIX * MODEL_MATRIX * vec4(bump, 0.0)).xyz * (FRONT_FACING ? 1.0 : -1.0));
	ALBEDO = mix(col, vec3(1.0), flash); ROUGHNESS = rough; METALLIC = metal; EMISSION = glow + vec3(1.0, 0.95, 0.85) * flash * 1.6;
}
