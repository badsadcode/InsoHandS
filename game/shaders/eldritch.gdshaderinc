// Shared by everything that should not be here: eyes that open and follow somebody, and letters that nobody taught us.
float ehash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }

// One eye in some of the cells of a grid. rgb: colour, a: 0 nothing, 1 lid, 2 white, 3 iris, 4 pupil.
vec4 eyes(vec2 p, vec2 target, float size, float share, float time) {
	vec2 c = floor(p / size); float h = ehash(c * 1.7 + 3.3); if (h > share) return vec4(0.0);
	float r = 0.19 + 0.13 * ehash(c + 4.4), turn = (ehash(c + 9.1) - 0.5) * 1.3; mat2 m = mat2(vec2(cos(turn), -sin(turn)), vec2(sin(turn), cos(turn)));
	vec2 mid = (c + 0.5 + (vec2(ehash(c + 1.1), ehash(c + 7.9)) - 0.5) * 0.3) * size, f = m * ((p - mid) / size), look = m * normalize(target - mid + 0.001) * r * 0.3;
	float open = smoothstep(-0.35, 0.3, sin(time * (0.2 + 0.3 * ehash(c + 2.2)) + h * 50.0)) * step(fract(time * 0.27 + h * 9.0), 0.955);
	float x = f.x / r; if (abs(x) > 1.15) return vec4(0.0); float lid = max(0.0, 1.0 - x * x) * r * 0.72 * open;
	if (abs(f.y) > lid + 0.05 * max(0.0, 1.3 - x * x)) return vec4(0.0);
	if (abs(f.y) > lid) return vec4(0.07, 0.03, 0.12, 1.0);
	float d = length(f - look); vec2 g = f - look;
	if (abs(g.x) < r * 0.13 * (1.0 - abs(g.y) / (r * 0.46))) return vec4(0.0, 0.0, 0.0, 4.0);
	if (d < r * 0.5) return vec4(mix(vec3(1.0, 0.75, 0.1), vec3(0.95, 0.25, 0.03), smoothstep(0.15, 0.5, d / r)), 3.0);
	return vec4(vec3(0.62, 0.68, 0.48) * (1.0 - 0.45 * abs(x)), 2.0);
}

// A letter in a box from 0 to 1: five by five fields, left and right alike, which is what makes it look like writing.
float rune(vec2 p, float id) {
	if (p.x < 0.0 || p.y < 0.0 || p.x >= 1.0 || p.y >= 1.0) return 0.0;
	vec2 c = floor(p * 5.0); c.x = abs(c.x - 2.0); if (c == vec2(0.0, 2.0)) return 1.0;
	return step(0.52, ehash(c + vec2(id * 3.7, id * 1.3)));
}
