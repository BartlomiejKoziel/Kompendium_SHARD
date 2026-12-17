// Tunel światła (czarny). Wciskany od spodu pokrywy szyjką w otwór rdzenia;
// kołnierz opiera się o spód pokrywy. Pochylony, żeby zebrać światło z diody RGB
// przesuniętej względem rdzenia. Druk szyjką w górę.
include <params.scad>
include <logo.scad>

module tunnel_body(grow, foot, z0, z1) {
    hull() {
        translate([0, 0, z1 - 0.01]) linear_extrude(0.01) core_shape(grow);
        translate([led_x - foot / 2, led_y - foot / 2, z0]) cube([foot, foot, 0.01]);
    }
}

module tunnel_assembled() {
    inner = -fit_press - neck_wall;
    difference() {
        tunnel_body(tunnel_flange, tunnel_foot, clear_z, lid_z);
        // kanał: ta sama bryła pomniejszona o ściankę, wysunięta poza oba końce
        tunnel_body(inner, tunnel_foot - 2 * tunnel_wall, clear_z - 0.5, lid_z + 0.5);
    }
    // szyjka: pierścień w otworze pokrywy, na nim opiera się wkładka
    translate([0, 0, lid_z]) linear_extrude(neck_h)
        difference() { core_shape(-fit_press); core_shape(inner); }
}

module tunnel() { translate([0, 0, -clear_z]) tunnel_assembled(); }

if (is_undef(ASSEMBLY)) { if (assembled) tunnel_assembled(); else tunnel(); }
