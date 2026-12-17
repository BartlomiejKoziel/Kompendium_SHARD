// Korpus obudowy SHARD Gateway (czarny). Druk dnem do stołu.
include <params.scad>

// Pęknięcia na bokach: [Y, Z] w układzie ściany (wzór ze szkicu 03-wizualizacja.html,
// Y = p · L/87, Z = 27 − r, ograniczone do pasa crack_zmin..crack_zmax minus pół szerokości).
crack_sketch = [
    [[0,8],[7,10.5],[13,7.5],[22,12],[29,10],[36,15],[44,14],[50,19],
     [58,17],[63,21],[71,20],[77,23.5],[87,22.5]],
    [[22,12],[24,18.5],[20,24.5]],
    [[44,14],[47,7.5],[55,5.5],[60,9]],
    [[63,21],[66,24.8]],
    [[71,20],[74,12.5],[81,10.5],[87,12]],
    [[13,7.5],[15.5,5]],
];
function crack_pt(q) = [q[0] * L / 87,
    min(max(H - q[1], crack_zmin + crack_w / 2), crack_zmax - crack_w / 2)];
crack_paths = [for (poly = crack_sketch) [for (q = poly) crack_pt(q)]];

module rounded_rect(w, l, r) {
    translate([r, r]) offset(r = r) square([w - 2 * r, l - 2 * r]);
}

module outer_shell() {
    c = foot_chamfer;
    hull() {
        linear_extrude(0.01)
            translate([c, c]) rounded_rect(W - 2 * c, L - 2 * c, corner_r - c);
        translate([0, 0, c]) linear_extrude(H - c) rounded_rect(W, L, corner_r);
    }
}

// Zaokrąglony prostokąt w płaszczyźnie XZ, wysunięty wzdłuż Y.
module plug_profile(w, h, r, y0, y1) {
    translate([usb_x, y1, usb_z]) rotate([90, 0, 0])
        linear_extrude(y1 - y0)
            translate([-w / 2, -h / 2]) rounded_rect(w, h, r);
}

module usb_hole() {
    plug_profile(plug_w, plug_h, plug_r, -1, wall + 1);
    c = plug_chamfer;
    hull() {
        plug_profile(plug_w + 2 * c, plug_h + 2 * c, plug_r + c, -1, 0);
        plug_profile(plug_w, plug_h, plug_r, -1, c);
    }
}

module crack_side() {
    for (poly = crack_paths)
        for (i = [0 : len(poly) - 2])
            hull()
                for (q = [poly[i], poly[i + 1]])
                    translate([crack_d - 1, q[0], q[1]])
                        rotate([0, 90, 0]) cylinder(d = crack_w, h = 1, $fn = 12);
}

module body() {
    difference() {
        outer_shell();
        translate([wall, wall, floor_t]) cube([cav_w, cav_l, H]);
        // rowki pokrywy: boki od rowka przedniego do tyłu (wylot przez wycięcie tylnej ścianki)
        for (x = [wall - groove_d, W - wall])
            translate([x, wall - groove_d, groove_z0])
                cube([groove_d, L, groove_z1 - groove_z0]);
        // rowek przedni: pokrywa wjeżdża w przednią ściankę (szczelne czoło)
        translate([wall - groove_d, wall - groove_d, groove_z0])
            cube([cav_w + 2 * groove_d, groove_d + 0.01, groove_z1 - groove_z0]);
        translate([wall - groove_d, L - wall - 0.01, back_cut_z])
            cube([cav_w + 2 * groove_d, wall + 1, H]);
        usb_hole();
        crack_side();
        translate([W, 0, 0]) mirror([1, 0, 0]) crack_side();
    }
}

// Krążki w narożnikach (tylko do druku): trzymają rogi przy stole, po druku się je odrywa.
module ears() {
    for (x = [0, W], y = [0, L])
        translate([x, y, 0]) cylinder(d = ear_d, h = ear_h, $fn = 64);
}

module body_print() { union() { body(); if (ears) ears(); } }

if (is_undef(ASSEMBLY)) body_print();
