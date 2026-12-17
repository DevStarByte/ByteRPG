// Soft cel lighting: three tones with gentle edges, a warm rim where the sun grazes, and a painted color
// variation in world space (no texture files), so flat colors read like soft gouache instead of plastic.
shader_type spatial;
render_mode specular_disabled;

uniform vec4 albedo : source_color = vec4(1.0);
uniform float grain = 0.05; // painted variation; the ground uses more
uniform float dabs = 0.0; // soft round dabs on the ground (grass and snow pattern)
uniform vec3 shadow_tint : source_color = vec3(0.72, 0.66, 1.0); // sun shadows go cool lilac, not grey

varying vec3 world_pos;

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float n = noise(world_pos * 0.35) * 0.65 + noise(world_pos * 1.7) * 0.35;
	vec3 c = albedo.rgb * (1.0 + (n - 0.5) * 2.0 * grain);
	if (dabs > 0.0) {
		// broad meadow patches, so big ground planes don't read as one flat color
		c *= 1.0 + (noise(world_pos * 0.06) - 0.5) * 0.5;
		// a jittered grid of soft round dabs, a little lighter than the ground
		vec2 cell = floor(world_pos.xz * 1.6);
		vec2 f = fract(world_pos.xz * 1.6);
		vec2 center = vec2(hash(vec3(cell, 1.0)), hash(vec3(cell, 2.0))) * 0.6 + 0.2;
		float d = length(f - center);
		float on = step(0.55, hash(vec3(cell, 3.0)));
		c = mix(c, c * (1.0 + dabs), on * (1.0 - smoothstep(0.08, 0.16, d)));
	}
	ALBEDO = c;
}

void light() {
	float ndl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION;
	float band = mix(0.25, 0.6, smoothstep(0.08, 0.16, ndl));
	band = mix(band, 1.0, smoothstep(0.5, 0.6, ndl));
	// the shadow floor is for the sun only: lamps fade out with distance, or their light fills square screen tiles
	vec3 tint = vec3(1.0);
	if (!LIGHT_IS_DIRECTIONAL) band *= ATTENUATION;
	else tint = mix(shadow_tint, vec3(1.0), smoothstep(0.08, 0.16, ndl));
	DIFFUSE_LIGHT += LIGHT_COLOR * band * tint / PI;
	// warm rim on edges that face the light
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * smoothstep(0.0, 0.3, ndl);
	DIFFUSE_LIGHT += LIGHT_COLOR * rim * 0.25 / PI;
}
