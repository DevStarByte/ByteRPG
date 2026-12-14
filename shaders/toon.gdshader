// Banded cel lighting: 3 flat steps, no specular, so low-res pixels read as clean color blocks.
shader_type spatial;
render_mode specular_disabled;

uniform vec4 albedo : source_color = vec4(1.0);

void fragment() {
	ALBEDO = albedo.rgb;
}

void light() {
	float ndl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION;
	float band = ndl > 0.55 ? 1.0 : (ndl > 0.12 ? 0.6 : 0.25);
	DIFFUSE_LIGHT += LIGHT_COLOR * band / PI;
}
