// Paint for the modelled mech parts (assets/mechs/*.glb). No textures and no UVs: the Blender build writes masks into
// the vertex colours (art/mechkit/masks.py) and this shader paints from them, in mesh space so nothing swims.
//   COLOR.r  region: 0 bare metal, 0.25 glass, 0.5 base paint, 1 pattern paint (constant per part)
//   COLOR.g  edge wear: 1 on convex edges, falling to 0 a few centimetres into each face
//   COLOR.b  cavity: 1 in the open, toward 0 in inside corners
// Three values carry the read: dark bare metal for frame, joints and guns; the base colour for armour; the lighter
// or more saturated pattern colour on chosen plates (the team colour).
shader_type spatial;
render_mode blend_mix, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.36, 0.40, 0.35);
uniform vec3 pattern_color : source_color = vec3(0.77, 0.42, 0.17);
uniform vec3 metal_color : source_color = vec3(0.16, 0.165, 0.175);
uniform vec3 worn_color : source_color = vec3(0.52, 0.51, 0.49);
uniform vec3 grime_color : source_color = vec3(0.20, 0.165, 0.13);
uniform vec3 glass_color : source_color = vec3(0.03, 0.07, 0.09);
uniform vec3 glass_glow : source_color = vec3(0.05, 0.32, 0.42);
uniform float paint_roughness : hint_range(0.0, 1.0) = 0.58;
uniform float wear : hint_range(0.0, 1.0) = 0.55;
uniform float grime : hint_range(0.0, 1.0) = 0.5;
uniform sampler2D noise : hint_default_white, filter_linear_mipmap, repeat_enable;

varying vec3 mesh_pos;
varying vec3 mesh_normal;
varying vec3 mask;

void vertex() {
	mesh_pos = VERTEX;
	mesh_normal = NORMAL;
	mask = COLOR.rgb;
}

vec3 tri_weights(vec3 n) {
	vec3 w = pow(abs(n), vec3(4.0));
	return w / (w.x + w.y + w.z);
}

float tri_noise(vec3 p, vec3 w, float scale) {
	return texture(noise, p.zy * scale).r * w.x + texture(noise, p.xz * scale).r * w.y + texture(noise, p.xy * scale).r * w.z;
}

void fragment() {
	vec3 p = mesh_pos;
	vec3 n = normalize(mesh_normal);
	vec3 w = tri_weights(n);
	float big = tri_noise(p, w, 0.3);
	float mid = tri_noise(p, w, 1.2);
	float fine = tri_noise(p, w, 4.5);

	float region = mask.r;
	float is_metal = 1.0 - step(0.125, region);
	float is_glass = step(0.125, region) * (1.0 - step(0.375, region));
	float is_pattern = step(0.75, region);

	// Paint, slightly uneven.
	vec3 paint = mix(base_color, pattern_color, is_pattern) * (0.9 + 0.2 * mid);

	// Edge wear: the mask gives the band, noise breaks its inner border and scatters chips over the faces.
	float edge = mask.g;
	float chipped = smoothstep(0.55 - 0.45 * wear, 0.95 - 0.45 * wear, edge * (0.55 + 0.9 * fine));
	chipped = max(chipped, step(0.985 - 0.06 * wear, fine * 0.5 + big * 0.55) * wear);

	// Grime: big patches, streaks down the sides, and it gathers in cavities.
	float cavity = 1.0 - mask.b;
	float streak = texture(noise, vec2(p.x * 2.1 + p.z * 1.6, p.y * 0.22)).r;
	float side = 1.0 - abs(n.y);
	float dirt = clamp((big - 0.48) * 1.8 + (streak - 0.52) * 1.4 * side + cavity * 0.9, 0.0, 1.0) * grime;

	vec3 col = paint;
	col = mix(col, grime_color, dirt * 0.6);
	col = mix(col, worn_color * (0.85 + 0.3 * fine), chipped);
	float rough = mix(paint_roughness + 0.25 * dirt, 0.42, chipped);
	float metallic = mix(0.08, 0.85, chipped);

	// Bare metal parts: dark, a little oily, brighter on worn edges.
	vec3 bare = metal_color * (0.8 + 0.4 * mid);
	bare = mix(bare, worn_color * 0.8, edge * 0.55 * (0.4 + 0.9 * fine));
	bare = mix(bare, grime_color * 0.7, clamp(cavity * 0.8 + (big - 0.55) * 1.2, 0.0, 1.0) * grime);
	col = mix(col, bare, is_metal);
	rough = mix(rough, 0.5 + 0.2 * mid, is_metal);
	metallic = mix(metallic, 0.75, is_metal);

	// Glass: dark, glossy, faintly lit from inside.
	col = mix(col, glass_color, is_glass);
	rough = mix(rough, 0.08, is_glass);
	metallic = mix(metallic, 0.6, is_glass);

	ALBEDO = col * mix(1.0, 0.72, cavity * (1.0 - is_glass));
	ROUGHNESS = clamp(rough + (fine - 0.5) * 0.1, 0.05, 1.0);
	METALLIC = metallic;
	EMISSION = glass_glow * 0.22 * is_glass;
}
