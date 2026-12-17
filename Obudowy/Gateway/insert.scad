// Wkładka rdzenia (półprzezroczysta). Druk płasko. Siedzi na szyjce tunelu,
// góra równo ze znakiem (złożona Z lid_z + neck_h .. lid_z + lid_t + relief_h).
include <params.scad>
include <logo.scad>

insert_h = lid_t + relief_h - neck_h;    // 1,2

module insert() { linear_extrude(insert_h) core_shape(-fit_press); }
module insert_assembled() { translate([0, 0, lid_z + neck_h]) insert(); }

if (is_undef(ASSEMBLY)) { if (assembled) insert_assembled(); else insert(); }
