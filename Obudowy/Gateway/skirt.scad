// Zaślepka tyłu (czarna). Klejona CA do tylnego końca pokrywy, wypust w kanale
// od spodu pokrywy. Zamyka wycięcie tylnej ścianki, wysuwa się razem z pokrywą.
// Druk na boku: tylna (zewnętrzna) ścianka na stole.
include <params.scad>

skirt_z0 = back_cut_z + skirt_gap;       // 18,6

module skirt_assembled() {
    translate([lid_x0, L - wall, skirt_z0]) cube([lid_w, wall, lid_z - skirt_z0]);
    for (s = skirt_segments) {
        x0 = s[0] == lid_x0 ? s[0] : s[0] + skirt_gap;
        x1 = s[1] == lid_x0 + lid_w ? s[1] : s[1] - skirt_gap;
        translate([x0, skirt_ch_y - skirt_tongue_w / 2, lid_z - 0.01])
            cube([x1 - x0, skirt_tongue_w, skirt_ch_d + 0.01]);
    }
}

module skirt() {
    rotate([-90, 0, 0]) translate([0, -L, -skirt_z0]) skirt_assembled();
}

if (is_undef(ASSEMBLY)) { if (assembled) skirt_assembled(); else skirt(); }
