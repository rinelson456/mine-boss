// Terrain colouring. Two modes:
//  - strata (default): each fragment takes the colour of the layer at its own height, using
//    each cell's ORIGINAL layer tops, so pit walls show the bands they cut through.
//  - exposed: the old per-cell colour of the exposed layer, from the vertex colour.
// Original tops stay valid after any dig because digging only removes material from the top
// of a column. Spoil piles (TER-04) would add material above them and need this revisited.
shader_type spatial;
render_mode cull_disabled;

// One texel per cell (nearest, exact fetch), metres:
// r = bedrock top, g = pay streak top, b = gravel top, a = overburden top.
// Above the overburden top is topsoil.
uniform sampler2D layer_tops : filter_nearest, repeat_disable;
uniform float cell_size_m = 1.0;
// Topsoil, overburden, gravel, pay streak, bedrock; authored as sRGB (LayerColors.cs).
uniform vec4 layer_colors[5];
uniform bool strata_mode = true;
// Sample just below the fragment, so a layer of zero thickness at the surface (the creek bed
// has no topsoil or overburden) shows the layer beneath it.
uniform float surface_bias_m = 0.01;

varying float world_y;
varying vec4 tops;

vec3 srgb_to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void vertex() {
    vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_y = world.y;
    // Fetched per vertex and interpolated like the height itself, so on undug ground the
    // fragment height and the layer tops agree exactly; on walls both blend between cells.
    ivec2 cell = ivec2(round(world.xz / cell_size_m));
    tops = texelFetch(layer_tops, cell, 0);
}

void fragment() {
    // COLOR.a carries the per-cell brightness jitter in both modes.
    vec3 srgb;
    if (strata_mode) {
        float h = world_y - surface_bias_m;
        int layer = 4;                 // bedrock
        if (h > tops.r) layer = 3;     // pay streak
        if (h > tops.g) layer = 2;     // gravel
        if (h > tops.b) layer = 1;     // overburden
        if (h > tops.a) layer = 0;     // topsoil
        srgb = layer_colors[layer].rgb * COLOR.a;
    } else {
        srgb = COLOR.rgb;              // already shaded per cell
    }
    ALBEDO = srgb_to_linear(srgb);
    ROUGHNESS = 0.95;
}
