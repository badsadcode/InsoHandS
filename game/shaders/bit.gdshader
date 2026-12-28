// Sparks, drops, splinters (Bits.cs). COLOR: colour, INSTANCE_CUSTOM.x: glow
shader_type spatial;
varying float glow;
void vertex() { glow = INSTANCE_CUSTOM.x; }
void fragment() { ALBEDO = COLOR.rgb; ROUGHNESS = 0.35; EMISSION = COLOR.rgb * glow; }
