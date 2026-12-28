// Something drawn that lies on a floor or a wall: hand prints, scorch marks, cracks, a trail. A sheet has `frames` pictures side by side.
shader_type spatial;
render_mode cull_back, shadows_disabled;
uniform sampler2D sheet : source_color, filter_nearest, repeat_disable;
uniform float frames = 1.0;
uniform float rough = 0.1;
uniform vec3 tint = vec3(1.0);
instance uniform float frame = 0.0;
void fragment() { vec4 c = texture(sheet, vec2((UV.x + frame) / frames, UV.y)); if (c.a < 0.4) discard; ALBEDO = c.rgb * tint; ROUGHNESS = rough; }
