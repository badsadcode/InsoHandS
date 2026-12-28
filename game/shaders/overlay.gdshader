// Laid over characters from AvatarLab and BadMonsters: the white blink of a hit, and a rim of light in the colour of their side. The rim only shows close to the hero: what is far away in the dark stays in the dark.
shader_type spatial;
render_mode unshaded, blend_add, shadows_disabled;
global uniform vec3 hero_at;
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;
instance uniform vec4 rim : source_color = vec4(0.0);
void fragment() { float near = 1.0 - smoothstep(2.0, 6.0, distance((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xz, hero_at.xz)); float r = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 5.0) * 0.55; ALBEDO = vec3(1.0, 0.95, 0.85) * flash * 0.45 + rim.rgb * rim.a * r * near; }
