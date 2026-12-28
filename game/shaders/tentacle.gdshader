// One tube that is bent here, on the graphics card: from its foot over `bend` to `tip`. Tentacles.cs only moves those two points.
shader_type spatial;
instance uniform vec3 bend = vec3(0.0, 1.2, 0.0);
instance uniform vec3 tip = vec3(0.5, 1.6, 0.0);
instance uniform float thick = 0.16;
instance uniform float wave = 0.2;
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D skin : source_color, filter_nearest_mipmap, repeat_enable;
varying vec3 o; // along, around (as a direction)
vec3 curve(float t, float time, float id) { float s = 1.0 - t; return 2.0 * s * t * bend + t * t * tip + vec3(sin(time * 2.1 + t * 5.0 + id), 0.3 * sin(time * 1.3 + id), cos(time * 1.7 + t * 4.3 + id)) * wave * t; }
void vertex() {
	float t = clamp(VERTEX.y + 0.5, 0.0, 1.0), time = floor(TIME * 12.0) / 12.0, id = NODE_POSITION_WORLD.x * 3.1 + NODE_POSITION_WORLD.z * 1.7;
	vec3 p = curve(t, time, id), d = normalize(curve(t + 0.03, time, id) - curve(t - 0.03, time, id)), x = normalize(cross(d, vec3(0.13, 0.05, 1.0))), y = cross(x, d);
	vec2 around = VERTEX.xz; o = vec3(t, around); vec3 n = x * around.x + y * around.y;
	VERTEX = p + n * thick * mix(1.0, 0.1, pow(t, 0.85)); NORMAL = normalize(n + 0.0001);
}
void fragment() {
	float a = atan(o.y, o.z) / TAU + 0.5; vec3 col = texture(skin, vec2(abs(a * 2.0 - 1.0), o.x * 1.6)).rgb; // skin on one side, suckers on the other
	float under = step(0.62, o.y / max(length(o.yz), 0.001));
	float beat = smoothstep(0.86, 1.0, sin(o.x * 9.0 - TIME * 4.0));
	ALBEDO = mix(col, vec3(1.0), flash); ROUGHNESS = 0.16; RIM = 0.5; EMISSION = vec3(0.05, 0.9, 0.62) * beat * 0.5 * (1.0 - under) + vec3(0.8, 1.0, 0.9) * flash;
}
