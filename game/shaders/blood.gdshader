// Blood on a wall: a drawn blot, some spatter, and drips that go on running for a while. Glossy, so that mostly the torch finds it.
// One quad from the floor up. INSTANCE_CUSTOM: seed, time of birth, height of the blot in metres (negative: on a wall that the view from above cuts off), its radius (negative: ichor).
shader_type spatial;
render_mode cull_back, shadows_disabled;
uniform float now = 0.0;
uniform float above = 0.0; // 1: seen from above
uniform sampler2D red_blots : filter_nearest, repeat_disable;
uniform sampler2D ichor_blots : filter_nearest, repeat_disable;
varying flat vec4 what;
varying vec2 size;
varying vec3 along;
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float thick(vec2 p) {
	float r = abs(what.w), age = max(0.0, now - what.y), s = what.x; vec2 d = p - vec2(0.0, abs(what.z)); float t = 0.0;
	vec2 uv = d / (r * 2.7) * vec2(1.0, -1.0) + 0.5; if (uv.x > 0.0 && uv.x < 1.0 && uv.y > 0.0 && uv.y < 1.0) { vec2 at = vec2((uv.x + floor(mod(s, 4.0))) / 4.0, uv.y); vec4 c = what.w < 0.0 ? textureLod(ichor_blots, at, 0.0) : textureLod(red_blots, at, 0.0); t = c.a * (0.35 + 0.65 * (1.0 - length(uv - 0.5) * 1.6)); }
	vec2 c = floor(p * 11.0), f = fract(p * 11.0) - 0.5; float h = hash(c + s); // spatter around it
	if (h > 0.8 && length(d) < r * 2.1) t = max(t, 0.5 - length(f) * (1.1 + 2.0 * hash(c + s + 5.0)) - length(d) / r * 0.08);
	float column = floor(p.x * 10.0), k = hash(vec2(column, s)), x = fract(p.x * 10.0) - 0.5; // drips
	if (k > 0.45 && abs(d.x) < r * 0.8 && d.y < r * 0.3) { float run = r * (0.6 + 3.4 * hash(vec2(s, column))) * (1.0 - exp(-age * (0.12 + 0.35 * k))), left = run + d.y; float wide = left < 0.1 ? 0.3 : 0.14 + 0.1 * k; if (left > 0.0 && abs(x) < wide) t = max(t, 0.45 * (1.0 - abs(x) / wide) + 0.15); }
	return t;
}
void vertex() { what = INSTANCE_CUSTOM; along = normalize(MODEL_MATRIX[0].xyz); size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz)); }
void fragment() {
	if (above > 0.5 && what.z < 0.0) discard;
	vec2 p = (floor(vec2((UV.x - 0.5) * size.x, (1.0 - UV.y) * size.y) * 32.0) + 0.5) / 32.0; float t = thick(p); if (t < 0.12) discard;
	float e = 1.0 / 32.0; vec2 slope = clamp(vec2(t - thick(p + vec2(e, 0.0)), t - thick(p + vec2(0.0, e))) * 2.2, vec2(-0.8), vec2(0.8)); bool ichor = what.w < 0.0;
	ALBEDO = (ichor ? vec3(0.012, 0.12, 0.105) : vec3(0.23, 0.005, 0.007)) * mix(1.0, 0.45, smoothstep(0.2, 0.9, t)); ROUGHNESS = 0.1; SPECULAR = 0.75;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(along * slope.x, 0.0)).xyz + (VIEW_MATRIX * vec4(0.0, slope.y, 0.0, 0.0)).xyz);
}
