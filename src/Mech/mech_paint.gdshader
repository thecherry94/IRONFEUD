// Paint for the modelled mech parts (assets/mechs/*.glb). No UVs: the Blender build writes masks into the vertex
// colours (art/mechkit/masks.py) and this shader weathers from them, in mesh space so nothing swims.
//   COLOR.r  region: 0 bare metal, 0.25 glass, 0.5 base paint, 1 pattern paint (constant per part)
//   COLOR.g  edge wear: 1 on convex edges, falling to 0 a few centimetres into each face
//   COLOR.b  cavity: 1 in the open, toward 0 in inside corners
// The look is a machine that has been in the field: matt, sun-faded paint that is blotchy rather than flat; paint
// chipped off the edges in broken patches (primer at the rim, dark steel inside, some of it rusted) instead of a
// clean highlight line; grime in the corners and running down the sides; dust thick on the feet and thinning with
// height; scratches; and relief (paint thickness, grain, scratches) so the light catches it.
shader_type spatial;
render_mode blend_mix, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.36, 0.40, 0.35);
uniform vec3 pattern_color : source_color = vec3(0.77, 0.42, 0.17);
uniform vec3 metal_color : source_color = vec3(0.19, 0.195, 0.205);
uniform vec3 steel_color : source_color = vec3(0.50, 0.49, 0.47);
uniform vec3 primer_color : source_color = vec3(0.30, 0.14, 0.10);
uniform vec3 rust_color : source_color = vec3(0.27, 0.12, 0.05);
uniform vec3 grime_color : source_color = vec3(0.075, 0.065, 0.055);
uniform vec3 dust_color : source_color = vec3(0.46, 0.39, 0.30);
uniform vec3 glass_color : source_color = vec3(0.03, 0.07, 0.09);
uniform vec3 glass_glow : source_color = vec3(0.05, 0.32, 0.42);
uniform float fade : hint_range(0.0, 1.0) = 0.3;          // how far the paint has lost its colour
uniform float wear : hint_range(0.0, 1.0) = 0.5;          // chipping
uniform float grime : hint_range(0.0, 1.0) = 0.6;
uniform float dust : hint_range(0.0, 1.0) = 0.7;
uniform float dust_height = 6.0;                          // metres above the feet where the dust has thinned out
uniform float feet_y = 0.0;                               // world height of the ground under this mech
uniform float relief : hint_range(0.0, 3.0) = 1.0;
uniform sampler2D noise : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D scratches : hint_default_black, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 mesh_pos;
varying vec3 mesh_normal;
varying vec3 world_pos;
varying vec3 world_normal;
varying vec3 mask;

void vertex() {
	mesh_pos = VERTEX;
	mesh_normal = NORMAL;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize(mat3(MODEL_MATRIX) * NORMAL);
	mask = COLOR.rgb;
}

vec3 tri_weights(vec3 n) {
	vec3 w = pow(abs(n), vec3(6.0));
	return w / (w.x + w.y + w.z);
}

float tri(sampler2D tex, vec3 p, vec3 w, float scale) {
	return texture(tex, p.zy * scale).r * w.x + texture(tex, p.xz * scale + 0.37).r * w.y + texture(tex, p.xy * scale + 0.71).r * w.z;
}

void fragment() {
	vec3 p = mesh_pos;
	vec3 n = normalize(mesh_normal);
	vec3 w = tri_weights(n);
	float big = tri(noise, p, w, 0.23);
	float mid = tri(noise, p, w, 1.1);
	float fine = tri(noise, p, w, 4.7);
	float grain = tri(noise, p, w, 21.0);
	float scratch = tri(scratches, p, w, 0.9);

	float region = mask.r;
	float is_metal = 1.0 - step(0.125, region);
	float is_glass = step(0.125, region) * (1.0 - step(0.375, region));
	float is_pattern = step(0.75, region);
	float edge = mask.g;
	float cavity = 1.0 - mask.b;
	float up = clamp(world_normal.y, 0.0, 1.0);
	float side = 1.0 - abs(world_normal.y);

	// Paint: faded, blotchy, bleached where the sun sits on it, a fine mottle.
	vec3 paint = mix(base_color, pattern_color, is_pattern);
	paint = mix(paint, vec3(dot(paint, vec3(0.3, 0.59, 0.11))), fade * (0.6 + 0.8 * big));
	paint *= 0.78 + 0.36 * big;
	paint = mix(paint, paint * 1.18 + 0.025, up * fade * (0.5 + mid));
	paint *= 0.93 + 0.14 * grain;

	// Chips: on the edges where the noise allows, a few scattered over the faces, long ones along scratches.
	float chip_field = edge * 0.62 + fine * 0.62 + mid * 0.3 + scratch * 0.55;
	float chip_at = 1.25 - 0.3 * wear;
	float chip = smoothstep(chip_at, chip_at + 0.025, chip_field);
	float primer = smoothstep(chip_at - 0.07, chip_at - 0.02, chip_field) * (1.0 - chip);
	float rusted = smoothstep(0.42, 0.6, big * 0.6 + mid * 0.5) * (1.0 - 0.7 * edge);
	vec3 steel = mix(metal_color * 0.9, steel_color, clamp(edge * 0.8 + grain - 0.55, 0.0, 1.0));
	steel = mix(steel, rust_color * (0.7 + 0.6 * fine), rusted);

	// Dirt: grime packed into the corners and running down from them, dust from the ground up and on the tops.
	float streak = texture(noise, vec2(p.x * 1.7 + p.z * 2.3, p.y * 0.09)).r;
	streak = smoothstep(0.5, 0.78, streak) * side;
	float packed = clamp(cavity * 1.5 * (0.5 + mid), 0.0, 1.0);
	float dirt = clamp(packed + streak * (0.35 + 0.5 * big) + (big - 0.55) * 0.8, 0.0, 1.0) * grime;
	float low = 1.0 - smoothstep(0.0, dust_height, world_pos.y - feet_y);
	float dusty = clamp(low * low * (0.5 + 1.1 * mid) + up * 0.5 * (0.3 + mid) + packed * 0.25 * low, 0.0, 1.0) * dust;

	vec3 col = mix(paint, primer_color * (0.8 + 0.4 * fine), primer * 0.85);
	col = mix(col, steel, chip);
	float rough = 0.66 + 0.2 * (fine - 0.5);
	rough = mix(rough, mix(0.4 + 0.25 * grain, 0.9, rusted), chip);
	float metallic = chip * (1.0 - rusted) * 0.9;
	// Rust bleeding down from the chipped edges.
	float bleed = streak * smoothstep(0.3, 0.9, edge + big) * 0.35 * wear * (1.0 - chip);
	col = mix(col, rust_color * 1.3, bleed);

	// Bare metal parts: dark gunmetal, polished where it rubs, scratched bright, rusting in the corners.
	vec3 bare = metal_color * (0.7 + 0.6 * mid) * (0.9 + 0.2 * grain);
	float rubbed = clamp(edge * (0.35 + 0.9 * fine) + scratch * 0.8, 0.0, 1.0);
	bare = mix(bare, steel_color * 0.85, rubbed * 0.7);
	float bare_rust = clamp(cavity * 0.9 * (0.4 + mid) + (big - 0.64) * 1.1, 0.0, 1.0) * 0.5 * (1.0 - rubbed);
	bare = mix(bare, rust_color * (0.7 + 0.6 * fine), bare_rust);
	col = mix(col, bare, is_metal);
	rough = mix(rough, mix(0.5 + 0.3 * (fine - 0.5) - 0.2 * rubbed, 0.9, bare_rust), is_metal);
	metallic = mix(metallic, 0.9 * (1.0 - bare_rust), is_metal);

	// Dirt goes over everything but glass.
	float covered = 1.0 - is_glass;
	col = mix(col, grime_color, dirt * 0.8 * covered);
	rough = mix(rough, 0.85, dirt * 0.7 * covered);
	metallic *= 1.0 - dirt * 0.7 * covered;
	col = mix(col, dust_color * (0.85 + 0.3 * fine), dusty * 0.85 * covered);
	rough = mix(rough, 0.96, dusty * covered);
	metallic *= 1.0 - dusty * covered;

	// Glass: dark, glossy, faintly lit from inside, dusty at the edges.
	col = mix(col, mix(glass_color, dust_color * 0.5, dusty * 0.35), is_glass);
	rough = mix(rough, 0.1 + 0.3 * dusty, is_glass);
	metallic = mix(metallic, 0.6, is_glass);

	// Relief from a height field (metres, exaggerated): paint stands proud of the chips, grain, scratches cut in.
	float height = (grain * 0.0016 + fine * 0.0012) * (1.0 - is_glass) - chip * 0.0035 * (1.0 - is_metal) - scratch * 0.002 * (1.0 - is_glass) + dusty * mid * 0.002 * (1.0 - is_glass);
	vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
	float hx = dFdx(height), hy = dFdy(height);
	vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
	float det = dot(dpdx, r1);
	vec3 bumped = normalize(abs(det) * NORMAL - sign(det) * relief * (hx * r1 + hy * r2));
	// Far away the relief is below a pixel and only shimmers: fade it out.
	NORMAL = normalize(mix(bumped, NORMAL, smoothstep(25.0, 60.0, -VERTEX.z)));

	ALBEDO = col * mix(1.0, 0.6, cavity * (1.0 - is_glass));
	ROUGHNESS = clamp(rough, 0.06, 1.0);
	METALLIC = clamp(metallic, 0.0, 1.0);
	AO = mix(1.0, 0.55, cavity);
	EMISSION = glass_glow * 0.22 * is_glass;
}
