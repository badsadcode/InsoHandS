// The one-pixel lines that make 3D look drawn: dark where something stands in front of something else, light along edges that face the viewer.
shader_type spatial;
render_mode unshaded, blend_mul, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, cull_disabled;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform sampler2D normal_texture : hint_normal_roughness_texture, filter_nearest;
void vertex() { POSITION = vec4(VERTEX.xy, 1.0, 1.0); }
float dist(vec2 uv, mat4 inv) { vec4 v = inv * vec4(uv * 2.0 - 1.0, textureLod(depth_texture, uv, 0.0).r, 1.0); return -v.z / v.w; }
void fragment() {
	vec2 px = 1.0 / VIEWPORT_SIZE; float d = dist(SCREEN_UV, INV_PROJECTION_MATRIX); vec3 n = texture(normal_texture, SCREEN_UV).xyz * 2.0 - 1.0; bool deep = PROJECTION_MATRIX[3][3] < 0.5; // first person
	float front = 0.0, crease = 0.0, e[4]; vec2 dirs[4] = { vec2(1, 0), vec2(-1, 0), vec2(0, 1), vec2(0, -1) };
	for (int i = 0; i < 4; i++) e[i] = dist(SCREEN_UV + dirs[i] * px, INV_PROJECTION_MATRIX) - d;
	for (int i = 0; i < 4; i++) {
		vec3 m = texture(normal_texture, SCREEN_UV + dirs[i] * px).xyz * 2.0 - 1.0;
		// The neighbour lies far behind: this pixel is the rim of something. In perspective a floor also runs away, but evenly to both sides, which cancels out.
		front = max(front, deep ? step(0.06 + d * 0.035, e[i] + min(e[i ^ 1], 0.0)) : step(0.35, e[i]));
		crease = max(crease, step(0.35, 1.0 - dot(n, m)) * step(abs(e[i]), deep ? 0.04 * d : 0.2) * step(0.05, dot(n - m, vec3(0.3, 0.9, 0.3))));
	}
	ALBEDO = vec3(mix(1.0 + 0.35 * crease, deep ? mix(0.25, 1.0, smoothstep(4.0, 22.0, d)) : 0.22, front));
}
