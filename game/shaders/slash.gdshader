shader_type spatial;
render_mode unshaded, blend_add, shadows_disabled, depth_draw_never, cull_disabled;
instance uniform float age = 0.0;
instance uniform vec4 tint : source_color = vec4(1.0, 0.8, 0.5, 1.0);
void fragment() { float head = age * 1.6, a = smoothstep(head - 0.7, head, UV.x) * step(UV.x, head) * smoothstep(0.0, 0.5, UV.y); ALBEDO = tint.rgb * step(0.3, a) * a * 1.8; }
