// Złożenie obudowy (podgląd) i tryby testowe kolizji.
// check = "" → podgląd; "lid_in_body" | "sweep" | "pcb_clear" | "sanity" → przecięcie,
// które powinno być puste (poza "sanity", które sprawdza, że test w ogóle wykrywa kolizje).
ASSEMBLY = true;
include <params.scad>
include <logo.scad>
include <body.scad>
include <lid.scad>
include <insert.scad>
include <tunnel.scad>
include <skirt.scad>

check = "";
explode = 0;                              // > 0: pokrywa uniesiona o tyle mm (podgląd)
lid_top_view = false;                     // true: sama pokrywa w kolorach (render PNG)

module lid_set() {
    lid_assembled();
    insert_assembled();
    tunnel_assembled();
    skirt_assembled();
}

// Elementy płytki (ESP32 na płytce stykowej) z ostrożnym zapasem wysokości.
module board_envelope() {
    translate([wall, wall + 3, bb_top]) cube([cav_w, cav_l - 3, parts_h]);
}

module assembly() {
    color("#1b1b1e") body();
    translate([0, 0, explode]) {
        translate([0, 0, lid_z]) {
            color("#1b1b1e") lid_plate();
            color("#f5b83d") lid_relief();
        }
        color("#fff1c4", 0.85) insert_assembled();
        color("#2a2a2e") tunnel_assembled();
        color("#1b1b1e") skirt_assembled();
    }
    color("#3b6e4f", 0.35) board_envelope();
}

if (check == "lid_in_body") intersection() { body(); lid_set(); }
else if (check == "sweep") intersection() {
    body();
    hull() { tunnel_assembled(); translate([0, 90, 0]) tunnel_assembled(); }
}
else if (check == "pcb_clear") intersection() { lid_set(); board_envelope(); }
else if (check == "sanity") intersection() { body(); translate([0, 0, -1]) lid_assembled(); }
else if (lid_top_view) {
    color("#1b1b1e") lid_plate();
    color("#f5b83d") lid_relief();
    color("#fff1c4") translate([0, 0, -lid_z]) insert_assembled();
}
else assembly();
