// Terrain colouring. Two modes:
//  - strata (default): each fragment takes the colour of the layer at its own height, using each
//    cell's ORIGINAL layer tops, so pit walls show the bands they cut through.
//  - exposed: the per-cell colour of the exposed layer, from the vertex colour.
// Original tops stay valid after any dig because digging only removes material from the top of a
// column. Spoil piles (TER-04) will add material above them and need this revisited.
// Layer count and colours come from content; up to 9 layers (8 boundaries in two textures).
shader_type spatial;

// One texel per cell (nearest, exact fetch), metres. tops_a.r is the top of layer 1, .g layer 2,
// .b layer 3, .a layer 4; tops_b holds layers 5-8. Layer 0's top is the original surface.
uniform sampler2D tops_a : filter_nearest, repeat_disable;
uniform sampler2D tops_b : filter_nearest, repeat_disable;
uniform int layer_count = 5;
uniform float cell_size_m = 1.0;
// Authored as sRGB in materials.json.
uniform vec4 layer_colors[9];
uniform bool strata_mode = true;
// Sample just below the fragment, so a layer of zero thickness at the surface (the creek bed has no
// topsoil or overburden) shows the layer beneath it.
uniform float surface_bias_m = 0.01;
// Debug overlay (DEV-01): water depth per cell in metres, one texel per cell. Dry ground is greyed out.
uniform bool heatmap_mode = false;
uniform sampler2D water_depth_m : filter_nearest, repeat_disable;
uniform float heatmap_max_m = 2.0;

varying float world_y;
varying vec2 world_xz;
varying vec4 tops_low;
varying vec4 tops_high;

vec3 srgb_to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void vertex() {
    vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_y = world.y;
    world_xz = world.xz;
    // Fetched per vertex and interpolated like the height itself, so on undug ground the fragment height
    // and the layer tops agree exactly; on walls both blend between cells.
    ivec2 cell = ivec2(round(world.xz / cell_size_m));
    tops_low = texelFetch(tops_a, cell, 0);
    tops_high = texelFetch(tops_b, cell, 0);
}

void fragment() {
    // COLOR.a carries the per-cell brightness jitter in both modes.
    vec3 srgb;
    if (strata_mode) {
        float h = world_y - surface_bias_m;
        int layer = 0;
        for (int i = 1; i < layer_count; i++) {
            float top = i <= 4 ? tops_low[i - 1] : tops_high[i - 5];
            if (h <= top) {
                layer = i;
            }
        }
        srgb = layer_colors[layer].rgb * COLOR.a;
    } else {
        srgb = COLOR.rgb;
    }
    if (heatmap_mode) {
        float depth = texelFetch(water_depth_m, ivec2(round(world_xz / cell_size_m)), 0).r;
        vec3 grey = vec3(dot(srgb, vec3(0.3, 0.59, 0.11))) * 0.6;
        // Square-root scale so a few cm show up as clearly as a deep pool: blue, cyan, yellow, red.
        float t = clamp(sqrt(depth / heatmap_max_m), 0.0, 1.0);
        vec3 ramp = t < 0.33 ? mix(vec3(0.1, 0.2, 0.9), vec3(0.0, 0.9, 0.9), t / 0.33)
            : t < 0.66 ? mix(vec3(0.0, 0.9, 0.9), vec3(1.0, 0.9, 0.1), (t - 0.33) / 0.33)
            : mix(vec3(1.0, 0.9, 0.1), vec3(1.0, 0.15, 0.1), (t - 0.66) / 0.34);
        srgb = depth > 0.0 ? ramp : grey;
    }
    ALBEDO = srgb_to_linear(srgb);
    ROUGHNESS = 0.95;
}
