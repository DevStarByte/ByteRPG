// Inverted hull: back faces pushed out along normals, drawn as a flat darker color.
shader_type spatial;
render_mode unshaded, cull_front;

uniform vec4 color : source_color = vec4(0.2, 0.15, 0.25, 1.0);
uniform float width = 0.02;

void vertex() {
	VERTEX += NORMAL * width;
}

void fragment() {
	ALBEDO = color.rgb;
}
