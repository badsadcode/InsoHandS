// What is outside the laboratory. It should be rock.
shader_type spatial;
render_mode unshaded, shadows_disabled;
#include "eldritch.gdshaderinc"
uniform vec3 hero;
uniform float dread = 0.0;
varying vec3 w;
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(ehash(i), ehash(i + vec2(1, 0)), f.x), mix(ehash(i + vec2(0, 1)), ehash(i + vec2(1, 1)), f.x), f.y); }
void vertex() { w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 p = floor(w.xz * 32.0 + 0.001) / 32.0; float t = TIME * 0.12, n = noise(p * 0.35 + vec2(t, -t) + noise(p * 0.8 - t) * 2.0);
	vec3 col = mix(vec3(0.0), vec3(0.001, 0.003, 0.005), smoothstep(0.4, 0.9, n)); col += vec3(0.008, 0.02, 0.025) * step(0.9985, ehash(floor(p * 8.0)));
	vec4 e = eyes(p, hero.xz, 4.6, 0.05 + 0.55 * dread, TIME * 0.6); if (e.a > 0.0) col = e.rgb * (e.a > 2.5 ? 0.3 : 0.03) * (0.5 + 0.8 * dread);
	ALBEDO = col;
}
