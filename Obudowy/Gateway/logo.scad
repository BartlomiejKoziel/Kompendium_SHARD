// Znak SHARD (kierunek B) i napisy pokrywy, 2D, w mm, w układzie XY korpusu.
include <params.scad>

test_part = "";

shards = [
    [[558,79],  [558,355], [440,451], [232,348]],
    [[573,79],  [861,271], [677,423], [573,353]],
    [[870,284], [904,625], [699,558], [686,435]],
    [[689,578], [895,644], [607,931], [585,682]],
    [[458,660], [573,682], [595,932], [277,871]],
    [[224,368], [432,470], [447,648], [265,860]],
];
core = [[566,369], [670,438], [683,562], [578,665], [463,644], [448,465]];

// Diagram → mm: x_d → Y, y_d → X (patrząc z góry, porty po lewej).
module diagram_to_mm() {
    translate([core_x, core_y])
        mirror([1, -1])
            scale(logo_scale) translate([-566, -517]) children();
}

module shard_outlines() {
    for (p = shards)
        difference() {
            offset(delta = stroke / 2) diagram_to_mm() polygon(p);
            offset(delta = -stroke / 2) diagram_to_mm() polygon(p);
        }
}

module core_shape(grow = 0) {
    offset(delta = grow) diagram_to_mm() polygon(core);
}

// Napisy czytane z portami po lewej: kierunek czytania +Y, góra liter −X.
module lid_text() {
    translate([shard_text_x, text_y]) rotate(90)
        text("SHARD", size = 8, spacing = 1.15, halign = "center",
             font = "Liberation Mono:style=Bold");
    translate([gate_text_x, text_y]) rotate(90)
        offset(delta = gate_bold)
            text("GATEWAY", size = 3.5, spacing = 1.45, halign = "center",
                 font = "Liberation Mono:style=Bold");
}

if (test_part == "logo") linear_extrude(1) { shard_outlines(); lid_text(); }
if (test_part == "core") linear_extrude(1) core_shape();
