// The legs, tentacles and eyes that the plague gives to things.
shader_type spatial;
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D skin : source_color, filter_nearest_mipmap, repeat_enable;
varying vec3 o;
void vertex() { o = VERTEX; }
void fragment() {
	vec3 col = texture(skin, vec2(atan(o.x, o.z) / TAU, o.y)).rgb;
	ALBEDO = mix(col, vec3(1.0), flash); ROUGHNESS = 0.22; EMISSION = vec3(1.0, 0.95, 0.85) * flash * 1.6; RIM = 0.4;
}
