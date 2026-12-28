// Last step, on the finished small picture: fewer shades with ordered dithering, a cool shadow and warm light, dark corners, red when hurt.
// `dread` is what the hero has seen too much of: the picture swims, its colours come apart, and something closes in from the edges.
shader_type canvas_item;
uniform float shades = 20.0;
uniform float hurt = 0.0;
uniform float dread = 0.0;
uniform float retro = 1.0;
const float BAYER[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };
void fragment() {
	vec2 size = 1.0 / TEXTURE_PIXEL_SIZE; ivec2 p = ivec2(UV * size); vec2 v = UV - 0.5; float far = dot(v, v), mad = smoothstep(0.3, 1.0, dread);
	vec2 q = vec2(p) + floor(vec2(sin(TIME * 1.7 + float(p.y) * 0.045), cos(TIME * 1.3 + float(p.x) * 0.035)) * mad * 3.0 + 0.5); float split = floor(mad * (1.0 + 14.0 * far) + 0.4);
	vec3 c = vec3(texture(TEXTURE, (q + vec2(split, 0.0) + 0.5) / size).r, texture(TEXTURE, (q + 0.5) / size).g, texture(TEXTURE, (q - vec2(split, 0.0) + 0.5) / size).b);
	c = max(c - 0.006, 0.0) * 1.02; // black is black
	float l = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(c, c * vec3(0.78, 1.02, 1.16), (1.0 - smoothstep(0.0, 0.35, l)) * 0.6); c = mix(vec3(l), c, 1.18);
	c *= 1.0 - far * 0.75; c = mix(c, vec3(0.5, 0.02, 0.03), hurt * smoothstep(0.12, 0.5, far) * 0.9);
	float a = atan(v.y, v.x), arms = 0.09 * sin(a * 9.0 + TIME * 0.7 + sin(TIME * 0.5 + a * 4.0) * 2.0) + 0.05 * sin(a * 23.0 - TIME * 1.1); // tentacles, if one wants to see them
	c = mix(c, vec3(0.02, 0.0, 0.045), mad * smoothstep(0.62 - 0.22 * mad, 0.68 - 0.2 * mad, length(v * vec2(1.05, 1.15)) + arms) * 0.92);
	float b = (BAYER[(p.x & 3) + (p.y & 3) * 4] + 0.5) / 16.0 - 0.5, m = max(max(c.r, c.g), max(c.b, 0.0001)), k = floor(sqrt(m) * shades + 0.5 + b * 0.8) / shades;
	COLOR = vec4(mix(c, c * (k * k) / m, retro), 1.0);
}
