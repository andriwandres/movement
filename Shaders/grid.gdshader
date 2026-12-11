// World-space grid so speed and distance are easy to read while moving.
shader_type spatial;

uniform vec3 base_color : source_color = vec3(0.45);
uniform vec3 line_color : source_color = vec3(0.2);
uniform float cell_size = 1.0;
uniform float line_width = 0.03;
uniform int major_every = 8;

varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float grid(vec2 uv, float size, float width) {
	vec2 d = abs(fract(uv / size - 0.5) - 0.5) * size;
	return 1.0 - step(width, min(d.x, d.y));
}

void fragment() {
	vec3 n = abs(world_normal);
	vec2 uv = n.y > max(n.x, n.z) ? world_pos.xz : (n.x > n.z ? world_pos.zy : world_pos.xy);

	float minor = grid(uv, cell_size, line_width);
	float major = grid(uv, cell_size * float(major_every), line_width * 2.0);
	float line = max(minor * 0.6, major);

	ALBEDO = mix(base_color, line_color, line);
	ROUGHNESS = 0.9;
}
