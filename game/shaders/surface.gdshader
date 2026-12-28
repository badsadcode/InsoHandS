// Floors, walls, wall tops and ceilings of the laboratory: the drawn textures (Art.cs), and on top of them what the plague and the fighting left.
// UV.x: 0 top of a wall, 1 wall, 2 floor, 3 ceiling, 4 nothing at all. UV.y: style of the room. UV2.x: height of the floor it belongs to. COLOR: tint, and in alpha whether there is still power.
shader_type spatial;
#include "eldritch.gdshaderinc"
uniform sampler2D stains : filter_linear, repeat_disable; // r plague, g ichor, b burnt, a blood
uniform sampler2DArray floor_a : source_color, filter_nearest_mipmap, repeat_enable; // colour, roughness
uniform sampler2DArray floor_b : filter_nearest_mipmap, repeat_enable;               // normal, metal, glow
uniform sampler2DArray wall_a : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2DArray wall_b : filter_nearest_mipmap, repeat_enable;
uniform vec2 lab_size = vec2(84.0, 66.0);
uniform float grid = 32.0;
uniform vec3 hero;
uniform float dread = 0.0;
varying vec3 w;
varying vec3 wn;

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }

void vertex() { w = VERTEX; wn = NORMAL; }

void fragment() {
	vec3 n = normalize(wn), p = floor(w * grid + 0.001) / grid; int kind = int(UV.x + 0.5), style = int(UV.y + 0.5); float up = w.y - UV2.x, pup = p.y - UV2.x;
	bool side = kind == 1; vec2 wq = side ? vec2(abs(n.x) > 0.5 ? w.z : w.x, up) : w.xz, q = side ? vec2(abs(n.x) > 0.5 ? p.z : p.x, pup) : p.xz;
	vec3 right = side && abs(n.x) > 0.5 ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0), above = side ? vec3(0.0, 1.0, 0.0) : vec3(0.0, 0.0, -1.0);
	vec4 a, b; vec3 col, glow = vec3(0.0); vec2 dx = dFdx(wq), dy = dFdy(wq);
	if (side) {
		float h = hash(vec2(floor(wq.x / 2.0), floor((abs(n.x) > 0.5 ? w.x : w.z) + 0.01) * 0.37 + n.x + n.z)), layer = style == 2 ? 1.0 : style == 3 ? 2.0 : h < 0.2 ? 3.0 : h > 0.84 ? 4.0 : 0.0;
		float v = up; if (up > 2.44) { v = 1.36 + mod(up - 2.44, 0.94); if (layer > 2.5) layer = 0.0; } // the picture ends at 2.5 m, above that its plain part goes on
		vec2 uv = vec2(wq.x / 2.0, 1.0 - v / 2.5); vec2 s = vec2(0.5, -0.4); a = textureGrad(wall_a, vec3(uv, layer), dx * s, dy * s); b = textureGrad(wall_b, vec3(uv, layer), dx * s, dy * s);
		if (layer == 3.0) glow = vec3(0.75, 1.0, 0.92) * b.a * COLOR.a * 1.6;
	} else {
		float layer = float(style); if (kind == 0) layer = 5.0; if (kind == 3) layer = style == 3 ? 3.0 : style == 2 ? 2.0 : 0.0; if (kind == 2 && style >= 2 && hash(floor(w.xz) + 7.7) > 0.95) layer = 4.0;
		a = textureGrad(floor_a, vec3(wq / 4.0, layer), dx / 4.0, dy / 4.0); b = textureGrad(floor_b, vec3(wq / 4.0, layer), dx / 4.0, dy / 4.0);
	}
	col = a.rgb * (kind == 0 ? vec3(0.4) : mix(vec3(dot(COLOR.rgb, vec3(0.34))), COLOR.rgb, 0.8) * 2.7); float rough = clamp(a.a, 0.08, 1.0), metal = b.b * 0.85; vec2 t = b.rg * 2.0 - 1.0; vec3 bump = (right * t.x + above * t.y) * 0.9;
	if (kind == 3) { col *= 0.55; rough = max(rough, 0.6); }
	if (side) { col *= 0.6 + 0.4 * smoothstep(0.0, 0.7, pup); }
	if (kind == 2) {
		float dirt = noise(q * 0.9) * noise(q * 5.0); col *= 1.0 - 0.4 * smoothstep(0.25, 0.7, dirt); // old grime, and wet places
		float wet = smoothstep(0.66, 0.7, noise(q * 0.45 + 9.0)); rough = mix(rough, 0.13, wet); col *= 1.0 - 0.45 * wet; bump *= 1.0 - wet; metal = mix(metal, 0.25, wet);
	}

	vec4 s = texture(stains, (p.xz - n.xz * 0.02 + (side ? n.xz * 0.35 : vec2(0.0))) / lab_size); float ragged = noise(q * 2.3) * 0.6 + noise(q * 9.0) * 0.4;
	if (side) { s.g *= 1.0 - smoothstep(0.2, 1.3, pup + ragged * 0.6); s.r *= 1.0 - 0.8 * smoothstep(0.6, 3.6, pup + ragged * 0.8); s.a *= 1.0 - smoothstep(0.05, 0.4, pup + ragged * 0.3); }
	if (kind == 3) s = vec4(s.r * 0.85, 0.0, 0.0, 0.0);
	if (kind == 0 || kind == 4) s = vec4(0.0);
	float burnt = smoothstep(0.25, 0.6, s.b * (0.6 + ragged)); col *= 1.0 - 0.8 * burnt; rough = mix(rough, 0.9, burnt); glow *= 1.0 - burnt;
	float gooey = s.g * (0.35 + 0.95 * noise(q * 3.1 + 5.0) + 0.35 * noise(q * 11.0));
	if (gooey > 0.5) { float thick = smoothstep(0.5, 1.0, gooey); col = mix(col * vec3(0.15, 0.3, 0.32), vec3(0.012, 0.085, 0.08), 0.5 + 0.5 * thick); rough = 0.05; metal = 0.0; float oil = noise(q * 2.2 + TIME * 0.1) * 9.0; glow += (0.5 + 0.5 * cos(oil + vec3(0.0, 2.1, 4.2))) * vec3(0.004, 0.009, 0.011) * thick; bump += (right + above) * (noise(q * 14.0) - 0.5) * 0.8; }
	float pool = s.a * (0.45 + 0.8 * noise(q * 2.7 + 11.0) + 0.45 * noise(q * 12.0));
	if (pool > 0.36) { float deep = smoothstep(0.36, 0.95, pool); col = mix(col * vec3(0.4, 0.03, 0.03), vec3(0.125, 0.003, 0.004), 0.45 + 0.55 * deep); rough = mix(0.2, 0.04, deep); metal = 0.0; bump = mix(bump, (right * (noise(q * 9.0) - 0.5) + above * (noise(q * 9.0 + 7.0) - 0.5)) * 0.35, deep); }
	float sick = s.r * (0.6 + ragged * 0.8);
	vec4 fa = textureGrad(floor_a, vec3(wq / 4.0, 6.0), dx / 4.0, dy / 4.0), fb = textureGrad(floor_b, vec3(wq / 4.0, 6.0), dx / 4.0, dy / 4.0);
	if (sick > 0.45) {
		float rim = 1.0 - smoothstep(0.45, 0.52, sick), beat = 0.55 + 0.45 * sin(TIME * 2.2 - length(q - vec2(40.0)) * 0.9); vec2 f = fb.rg * 2.0 - 1.0;
		col = fa.rgb * 0.85 * (1.0 - 0.6 * rim); rough = clamp(fa.a * 0.7, 0.1, 0.6); metal = 0.0; bump = (right * f.x + above * f.y) * 1.6; glow = vec3(0.04, 0.85, 0.55) * fb.a * beat * 0.4;
		vec4 eye = eyes(q, side ? vec2(abs(n.x) > 0.5 ? hero.z : hero.x, hero.y + 1.4 - UV2.x) : hero.xz, 1.25, 0.34 + 0.4 * dread, TIME);
		if (eye.a > 0.5) { col = eye.rgb; rough = 0.08; glow = eye.a > 3.5 ? vec3(0.0) : eye.a > 2.5 ? eye.rgb * 0.5 : eye.rgb * 0.02; bump *= 0.2; }
	}
	if (kind == 4) { col = vec3(0.0); rough = 1.0; }
	ALBEDO = col; ROUGHNESS = rough; METALLIC = metal; EMISSION = glow; SPECULAR = pool > 0.36 ? 0.75 : 0.5;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(n + bump), 0.0)).xyz);
}
