// On the floor: a warning before a heavy blow. `done` runs from 0 to 1.
shader_type spatial;
render_mode unshaded, blend_add, shadows_disabled, depth_draw_never;
uniform vec4 tint : source_color = vec4(1.0, 0.25, 0.05, 1.0);
instance uniform float done = 0.0;
void fragment() { float r = length(UV - 0.5) * 2.0; if (r > 1.0) discard; float edge = step(0.93, r), fill = step(r, done); ALBEDO = tint.rgb * (edge * 1.6 + fill * 0.3 + 0.06) * (0.8 + 0.2 * sin(TIME * 30.0)); }
