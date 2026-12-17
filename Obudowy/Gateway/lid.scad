// Pokrywa (czarna płyta + żółty znak po M600). Pozycja druku: płyta Z 0–lid_t
// na stole, znak Z lid_t–lid_t+relief_h; X/Y jak w korpusie.
include <params.scad>
include <logo.scad>

module lid_plate() {
    difference() {
        translate([lid_x0, lid_y0, 0]) cube([lid_w, L - lid_y0, lid_t]);
        // otwór rdzenia na wylot
        translate([0, 0, -1]) linear_extrude(lid_t + 2) core_shape();
        // kanał zaślepki od spodu
        // (segmenty wydłużone o 1 mm tylko na zewnątrz, za krawędzie pokrywy)
        for (s = skirt_segments) {
            x0 = s[0] == lid_x0 ? s[0] - 1 : s[0];
            x1 = s[1] == lid_x0 + lid_w ? s[1] + 1 : s[1];
            translate([x0, skirt_ch_y - skirt_ch_w / 2, -1])
                cube([x1 - x0, skirt_ch_w, skirt_ch_d + 1]);
        }
        // wycięcie na palec przy tylnej krawędzi
        translate([W / 2 - finger_w / 2, L - finger_l, lid_t - finger_d])
            cube([finger_w, finger_l + 1, finger_d + 1]);
    }
}

module lid_relief() {
    translate([0, 0, lid_t]) linear_extrude(relief_h)
        difference() {
            union() { shard_outlines(); lid_text(); }
            core_shape();
        }
}

module lid() { lid_plate(); lid_relief(); }

module lid_assembled() { translate([0, 0, lid_z]) lid(); }

if (is_undef(ASSEMBLY)) lid();
