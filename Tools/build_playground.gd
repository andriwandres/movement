# Builds the sandbox level, res://Scenes/Playground.tscn (docs/playground.md): a walled city block
# with a park, rooftops, a construction site, a container yard, a playground, a high line, a skatepark
# and a pillar field, all connected, so it can be crossed any way and has no goal.
#
# Run from the project folder after building the C# project:
#   godot --headless --script res://Tools/build_playground.gd
# This overwrites Scenes/Playground.tscn, including any changes made to it in the editor.
#
# Axes: −Z is north (the player spawns facing it), +X is east, the ground is at y = 0. Sizes are in metres.
# Heights are picked from the movement numbers (docs/*.md), so each obstacle asks for a given move:
#   0.2–1.0 m, ≤ 1 m deep   vault over          1.0–2.0 m, deeper   vault onto
#   ≤ 1.39 m                jump onto           ≤ 2.31 m            crouch jump onto
#   ≤ 4.17 m above the feet ledge grab from a standing jump
#   1.2 m clearance         crawl (crouched hull 0.91 m, standing 1.83 m)
#   gaps ≤ 4.5 m            running jump        higher               needs speed or a drop
extends SceneTree

const OUT := "res://Scenes/Playground.tscn"
const GRID := "res://Shaders/grid.gdshader"
const PLAYER := "res://Scenes/Player.tscn"
const LADDER := "res://Scripts/World/Ladder.cs"

## Base colours of the grid material; the grid lines are a darker shade of the same colour.
const COLORS := {
	"ground": Color(0.42, 0.44, 0.46),
	"pavement": Color(0.6, 0.6, 0.58),
	"stone": Color(0.72, 0.69, 0.62),
	"brick": Color(0.58, 0.32, 0.26),
	"brick_dark": Color(0.42, 0.27, 0.24),
	"plaster": Color(0.78, 0.74, 0.66),
	"metal": Color(0.6, 0.63, 0.66),
	"bronze": Color(0.45, 0.36, 0.22),
	"wood": Color(0.62, 0.44, 0.27),
	"hedge": Color(0.28, 0.46, 0.22),
	"block": Color(0.75, 0.55, 0.3), # the test course's obstacle colour
	"red": Color(0.66, 0.22, 0.17),
	"blue": Color(0.2, 0.38, 0.6),
	"green": Color(0.22, 0.5, 0.36),
	"yellow": Color(0.88, 0.7, 0.2),
	"orange": Color(0.85, 0.45, 0.15),
	"perimeter": Color(0.24, 0.26, 0.3),
}
const CONTAINER_COLORS := ["red", "blue", "green", "orange"]

## Inner edge of the perimeter wall on each side.
const BOUND := 64.0
const SPAWN := Vector3(0, 0, 16)
const CYLINDER_SIDES := 32

var level: Node3D
var ladders: Node3D
var decor: Node3D
var _mats := {}
var _container_count := 0


func _initialize() -> void:
	level = Node3D.new()
	level.name = "Playground"

	_environment()
	ladders = _add(level, Node3D.new(), "Ladders") as Node3D
	decor = _add(level, Node3D.new(), "Decor") as Node3D

	_ground()
	_perimeter()
	_park()
	_high_line()
	_rooftops()
	_construction()
	_container_yard()
	_play_area()
	_skatepark()
	_pillar_field()
	_player_and_hud()

	var scene := PackedScene.new()
	var err := scene.pack(level)
	if err == OK:
		err = ResourceSaver.save(scene, OUT)
	print("Saved %s: %s" % [OUT, error_string(err)])
	level.free()
	quit(0 if err == OK else 1)


# --- Zones -------------------------------------------------------------------

func _environment() -> void:
	var sky := Sky.new()
	sky.sky_material = ProceduralSkyMaterial.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var world_env := WorldEnvironment.new()
	world_env.environment = env
	_add(level, world_env, "WorldEnvironment")

	var sun := DirectionalLight3D.new()
	sun.transform = Transform3D(
		Basis(Vector3(0.866, 0, -0.5), Vector3(-0.354, 0.707, -0.612), Vector3(0.354, 0.707, 0.612)),
		Vector3(0, 40, 0))
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 150.0
	_add(level, sun, "Sun")


## The ground, with the skatepark's drained pool cut into it.
func _ground() -> void:
	var g := _group("Ground")
	_block(g, "Floor", 0, 0, 2 * BOUND + 16, 2 * BOUND + 16, 4, "ground", -4)

	# Pool: 16 × 12 m, 2 m deep. The long sides slope at 35° (walkable), the short ends are
	# sheer 2 m walls: the highest vault there is, or a ledge grab.
	var cut := _block(g, "PoolCut", -22, 42, 16, 12, 2.2, "pavement", -2)
	cut.operation = CSGShape3D.OPERATION_SUBTRACTION
	var run := 2.0 / tan(deg_to_rad(35.0))
	_wedge(g, "PoolSlopeNorth", -22, 36 + run / 2, run, 16, 2, "north", "pavement", -2)
	_wedge(g, "PoolSlopeSouth", -22, 48 - run / 2, run, 16, 2, "south", "pavement", -2)
	_ladder("PoolLadder", -14, 42, 2, "west", -2)
	_plane("PoolFloor", Vector3(-22, -1.98, 42), Vector2(16, 12 - 2 * run), Color(0.55, 0.62, 0.66))


## Tall buildings around the block, so it cannot be left, even from the crane.
func _perimeter() -> void:
	var g := _group("Perimeter")
	var t := 4.0
	var h := 24.0
	var span := 2 * BOUND + 2 * t
	_block(g, "North", 0, -BOUND - t / 2, span, t, h, "perimeter")
	_block(g, "South", 0, BOUND + t / 2, span, t, h, "perimeter")
	_block(g, "West", -BOUND - t / 2, 0, t, span, h, "perimeter")
	_block(g, "East", BOUND + t / 2, 0, t, span, h, "perimeter")


## Centre, x and z within ±20: the spawn. Ground-level flow: vaults in every direction.
func _park() -> void:
	var g := _group("Park")
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			_plane("Grass%d%d" % [sx + 1, sz + 1], Vector3(12 * sx, 0.02, 12 * sz), Vector2(16, 16), Color(0.33, 0.5, 0.26))

	# Fountain: a 0.6 m rim to vault over, and a 1.6 m centre to vault onto.
	_ring(g, "FountainRim", 0, 0, 4.0, 3.5, 0.6, "stone")
	_cylinder(g, "FountainPillar", 0, 0, 0.7, 1.2, "stone")
	_cylinder(g, "FountainBowl", 0, 0, 1.4, 0.4, "stone", 1.2)
	_cylinder_mesh("FountainWater", Vector3(0, 0.25, 0), 3.45, 0.02, Color(0.25, 0.5, 0.75, 0.7))

	# Benches in a ring, 0.45 m high: vault over them on the way round.
	for k in 8:
		var a := deg_to_rad(22.5 + 45.0 * k)
		_block(g, "Bench%d" % k, sin(a) * 7.5, cos(a) * 7.5, 2.0, 0.5, 0.45, "wood", 0, rad_to_deg(a))

	# Statue (NW): a 2 m plinth, the highest vault onto; the statue on it is a ledge grab to a 4.2 m perch.
	_block(g, "Plinth", -12, -12, 3, 3, 2.0, "stone")
	_block(g, "Statue", -12, -12, 1, 1, 2.2, "bronze", 2.0)

	# Gazebo (NE): its 3.3 m roof is a ledge grab from the ground.
	for px in [-1.8, 1.8]:
		for pz in [-1.8, 1.8]:
			_block(g, "GazeboPost%d%d" % [int(px > 0), int(pz > 0)], 12 + px, -12 + pz, 0.3, 0.3, 3.0, "plaster")
	_block(g, "GazeboRoof", 12, -12, 4.4, 4.4, 0.3, "brick_dark", 3.0)

	# Hedge lane (SW): run west to east and vault each hedge on landing, at four heights.
	var heights := [0.6, 1.0, 1.2, 0.8]
	for i in heights.size():
		_block(g, "Hedge%d" % i, -18 + 4 * i, 12, 0.8, 5, heights[i], "hedge")

	# Picnic tables (SE): 0.78 m, vault over.
	for t in [[10.0, 10.0, 0.0], [14.0, 15.0, 30.0]]:
		_picnic_table(g, "PicnicTable%d" % int(t[0]), t[0], t[1], t[2])

	for p in [Vector2(7, 17), Vector2(17, 6), Vector2(18, 18), Vector2(-6, -18), Vector2(-18, -5)]:
		_tree(g, "Tree%d_%d" % [int(p.x), int(p.y)], p.x, p.y)


## An elevated walkway south of the park, 3.6 m up (a ledge grab anywhere), in three
## pieces with 3 m gaps to jump, and ramps down at both ends.
func _high_line() -> void:
	var g := _group("HighLine")
	var z := 25.5
	for seg in [["West", -25.0], ["Middle", 0.0], ["East", 25.0]]:
		_block(g, "Deck" + seg[0], seg[1], z, 22, 3, 0.6, "pavement", 3.0)
	for x in [-32, -24, -17, -8, 0, 8, 17, 24, 32]:
		_block(g, "Pier%d" % x, x, z, 0.8, 0.8, 3.0, "stone")
	_wedge(g, "RampWest", -42, z, 12, 3, 3.6, "east", "pavement")
	_wedge(g, "RampEast", 42, z, 12, 3, 3.6, "west", "pavement")


## North: four buildings along a street (z = −26 … −20), each reachable from the street.
func _rooftops() -> void:
	var g := _group("Rooftops")

	# R1, corner shop, 4 m: a ledge grab from the street, or from the dumpster (vault onto).
	_box_from(g, "ShopR1", Vector3(-22, 0, -38), Vector3(-10, 4, -26), "brick")
	_block(g, "Dumpster", -13, -25.3, 2.4, 1.4, 1.2, "green")
	_block(g, "DumpsterBack", -16, -38.7, 2.4, 1.4, 1.2, "green")
	_block(g, "AirConR1", -16, -32, 1.5, 0.9, 1.0, "metal", 4)
	_block(g, "HatchR1", -12, -35, 1.0, 1.0, 0.5, "metal", 4)

	# R2, apartments, 7 m: fire-escape ladders front and back; a balcony at 3.5 m (grab, then
	# grab the roof); or jump the 3 m gap from R1 and grab its edge 3 m up.
	_box_from(g, "ApartmentR2", Vector3(-7, 0, -44), Vector3(7, 7, -26), "plaster")
	_ladder("FireEscapeFront", 4, -26, 7, "south")
	_ladder("FireEscapeBack", 0, -44, 7, "north")
	# The balcony's parapet reaches down to 2 m: a ledge grab needs a face beside the hull, and
	# the head only rises to 3.22 m. With a thin slab, a running jump would pass under it.
	_box_from(g, "Balcony", Vector3(-4, 3.3, -26), Vector3(0, 3.5, -24.8), "plaster")
	_box_from(g, "BalconyParapet", Vector3(-4, 2.0, -24.95), Vector3(0, 3.3, -24.8), "plaster")
	# Stairwell hut (grab), and a water tower: grab its platform, climb the tank: the highest
	# perch on the rooftops, 12.55 m.
	_block(g, "StairwellR2", -3.5, -34.5, 3, 3, 2.5, "plaster", 7)
	for px in [-2.0, 2.0]:
		for pz in [-2.0, 2.0]:
			_block(g, "TowerLeg%d%d" % [int(px > 0), int(pz > 0)], 3 + px, -39 + pz, 0.3, 0.3, 2.8, "wood", 7)
	_block(g, "TowerPlatform", 3, -39, 4.6, 4.6, 0.25, "wood", 9.8)
	_cylinder(g, "WaterTank", 3, -39, 1.3, 2.5, "wood", 10.05)
	_ladder("WaterTankLadder", 3, -37.7, 2.5, "south", 10.05)

	# R3, warehouse, 5 m, 2.5 m east of R2 (drop down to it): the loading dock is a vault onto,
	# its roof edge a grab from the dock. On the roof: sawtooth skylights to run up and drop off,
	# and a duct to crawl through.
	_box_from(g, "WarehouseR3", Vector3(9.5, 0, -48), Vector3(26, 5, -26), "brick_dark")
	_box_from(g, "LoadingDock", Vector3(12, 0, -26), Vector3(24, 1.2, -23), "stone")
	for i in 3:
		_wedge(g, "Sawtooth%d" % i, 18.5, -31 - 6 * i, 3, 11, 1.4, "north", "metal", 5)
	_box_from(g, "DuctLeft", Vector3(10, 5, -46), Vector3(10.3, 6.2, -40), "metal")
	_box_from(g, "DuctRight", Vector3(11.7, 5, -46), Vector3(12, 6.2, -40), "metal")
	_box_from(g, "DuctTop", Vector3(10, 6.2, -46), Vector3(12, 6.5, -40), "metal")
	# Plank from R3 east to the playground's lookout tower, 5 m up.
	_box_from(g, "Plank", Vector3(26, 4.8, -30.3), Vector3(30, 5, -29.7), "wood")

	# Street clutter: cars to vault onto (1.4 m).
	_block(g, "CarWest", -31, -23, 4.2, 1.8, 1.4, "blue")
	_block(g, "CarEast", 8.5, -23, 4.2, 1.8, 1.4, "red")

	# Back alley: a 1.8 m fence (vault over, at a cost in speed) and pallet stacks.
	_box_from(g, "AlleyFenceWest", Vector3(-22, 0, -54.05), Vector3(-2, 1.8, -53.95), "metal")
	_box_from(g, "AlleyFenceEast", Vector3(2, 0, -54.05), Vector3(26, 1.8, -53.95), "metal")
	_block(g, "PalletsEast", 12, -51, 1.2, 1.2, 1.0, "wood")
	_block(g, "PalletsWest", -10, -58, 1.2, 1.2, 1.0, "wood")


## North-west: a 10 m tower under construction, scaffolding to climb it, and a crane.
func _construction() -> void:
	var g := _group("Construction")

	# R4, 10 m: too high to grab; reach it from the scaffold or the crane. Its east edge is
	# 4 m from R1 (4 m): a running jump down.
	_box_from(g, "TowerR4", Vector3(-36, 0, -50), Vector3(-26, 10, -36), "pavement")
	for p in [Vector2(-33, -46), Vector2(-29, -46), Vector2(-33, -40), Vector2(-29, -40)]:
		_block(g, "Rebar%d_%d" % [int(-p.x), int(-p.y)], p.x, p.y, 0.4, 0.4, 1.2, "metal", 10)

	# Scaffold, 2 m west of R4: four decks 2.5 m apart, staggered so the sky is open above the
	# part of each deck the next one does not cover: grab your way up (2.5 m each), or take
	# the ladders. The top deck is level with R4's roof, 2 m away.
	var decks := [[-50.0, -44.0, 2.5], [-46.0, -40.0, 5.0], [-50.0, -44.0, 7.5], [-44.0, -38.0, 10.0]]
	for i in decks.size():
		var d: Array = decks[i]
		_box_from(g, "Deck%d" % (i + 1), Vector3(d[0], d[2] - 0.2, -46), Vector3(d[1], d[2], -38), "wood")
	for x in [-50.0, -46.0, -44.0, -40.0, -38.0]:
		for z in [-45.9, -38.1]:
			_block(g, "Pole%d_%d" % [int(-x), int(-z)], x, z, 0.15, 0.15, 10, "metal")
	_ladder("ScaffoldLadder1", -50, -42, 2.5, "west")
	_ladder("ScaffoldLadder2", -40, -42, 5, "east")

	# Crane: an 18 m mast with a ladder; the jib is flush with its top, 1.2 m wide, and runs
	# from the counterweight to above the construction site: walk it, then drop.
	_block(g, "CraneMast", -46, -56, 2, 2, 18, "yellow")
	_ladder("CraneLadder", -45, -56, 18, "east")
	_box_from(g, "CraneJib", Vector3(-46.6, 17.4, -62), Vector3(-45.4, 18, -30), "yellow")
	_box_from(g, "CraneCounterweight", Vector3(-47.2, 18, -62), Vector3(-44.8, 19.5, -59.6), "stone")

	# Ground: a culvert to crawl through (1.35 m inside), and jersey barriers to vault.
	var culvert := _ring(g, "Culvert", -57, -40, 1.0, 0.8, 8, "stone")
	culvert.position.y = 0.55
	culvert.rotation_degrees.x = 90
	for x in [-56, -50, -44]:
		_block(g, "Barrier%d" % -x, x, -28, 3, 0.6, 0.8, "stone")


## West: shipping containers (2.6 m, a ledge grab) stacked one to three high in rows,
## with aisles to run and gaps to jump between stacks.
func _container_yard() -> void:
	var g := _group("Containers")
	# [x, z, length, stack height, base level]
	var stacks := [
		[-52, -16, 12, 1, 0], [-41, -16, 6, 2, 0], [-32, -16, 6, 1, 0],
		[-57, -10, 6, 3, 0], [-44, -10, 12, 1, 0], [-44, -10, 6, 1, 1],
		[-52, -2, 12, 1, 0], [-49, -2, 6, 1, 1], [-39, -2, 6, 1, 0],
		[-54, 6, 12, 2, 0], [-38, 6, 12, 1, 0],
		[-53, 14, 6, 1, 0], [-40, 14, 12, 3, 0],
	]
	for s in stacks:
		for tier in s[3]:
			_container(g, s[0], s[1], s[2], s[4] + tier)
	# One turned across the row.
	_container(g, -31, -10, 6, 0, 90)
	_ladder("ContainerLadderNorth", -54, -10, 7.8, "east")
	_ladder("ContainerLadderSouth", -46, 14, 7.8, "west")
	for p in [Vector2(-46, -6), Vector2(-34, 2), Vector2(-52, 10)]:
		_block(g, "Pallets%d_%d" % [int(-p.x), int(p.y)], p.x, p.y, 1.2, 0.9, 1.0, "wood")


## East: a children's playground behind a 1 m fence (vault over), linked to the rooftops by
## the plank and the lookout tower.
func _play_area() -> void:
	var g := _group("PlayArea")
	_box_from(g, "FenceNorth", Vector3(27.95, 0, -20), Vector3(28.05, 1.0, -2), "wood")
	_box_from(g, "FenceSouth", Vector3(27.95, 0, 2), Vector3(28.05, 1.0, 20), "wood")

	# Lookout tower, 5 m (ladder, or the plank from R3), with a slide down to the east.
	_platform(g, "Lookout", Vector3(30, 4.7, -32), Vector3(34, 5.0, -28), "wood")
	_ladder("LookoutLadder", 32, -28, 5, "south")
	_wedge(g, "LookoutSlide", 39, -30, 10, 2, 5, "west", "yellow")

	# Jungle gym, rising west to east: 1.4 m (vault onto, crawl under), 3.0 m and 4.6 m (each
	# a 1.6 m vault onto from the one before). A cargo net and a slide on the 3 m deck.
	_platform(g, "GymLow", Vector3(40, 1.2, -10), Vector3(44, 1.4, -6), "red")
	_platform(g, "GymCore", Vector3(44, 2.7, -10), Vector3(48, 3.0, -6), "blue")
	_platform(g, "GymHigh", Vector3(48, 4.3, -9.5), Vector3(51, 4.6, -6.5), "yellow")
	_ladder("CargoNet", 46, -10, 3, "north", 0, 3.0, Color(0.85, 0.8, 0.65))
	_wedge(g, "GymSlide", 46, -3, 6, 1.6, 3, "north", "yellow")

	# Monkey bars at 2.4 m from the high deck to a 3 m tower: run along the top, or walk under.
	_platform(g, "BarsTower", Vector3(57, 2.7, -9.5), Vector3(60, 3.0, -6.5), "red")
	for z in [-9.4, -6.6]:
		_box_from(g, "BarsRail%d" % int(-z * 10), Vector3(51, 2.32, z - 0.04), Vector3(57, 2.4, z + 0.04), "metal")
	for i in 15:
		var x := 51.2 + 0.4 * i
		_box_from(g, "Bar%d" % i, Vector3(x - 0.03, 2.34, -9.4), Vector3(x + 0.03, 2.4, -6.6), "metal")

	# Swing set: balance along its 2.75 m top beam.
	for x in [34.6, 41.4]:
		for z in [11.2, 12.8]:
			_block(g, "SwingPost%d_%d" % [int(x), int(z * 10)], x, z, 0.12, 0.12, 2.6, "red")
	_box_from(g, "SwingBeam", Vector3(34.5, 2.6, 11.925), Vector3(41.5, 2.75, 12.075), "red")
	for x in [36.5, 39.5]:
		_box_mesh("SwingSeat%d" % int(x), Vector3(x, 0.5, 12), Vector3(0.6, 0.05, 0.3), Color(0.15, 0.15, 0.15))
		for dx in [-0.25, 0.25]:
			_box_mesh("SwingChain%d_%d" % [int(x), int(dx * 100)], Vector3(x + dx, 1.55, 12), Vector3(0.02, 2.1, 0.02), Color(0.7, 0.7, 0.7))

	# Sandbox with a 0.3 m rim (about the lowest vault there is).
	for side in [["N", 48.0, 9.125, 6.0, 0.25], ["S", 48.0, 14.875, 6.0, 0.25], ["W", 45.125, 12.0, 0.25, 5.5], ["E", 50.875, 12.0, 0.25, 5.5]]:
		_block(g, "SandboxRim" + side[0], side[1], side[2], side[3], side[4], 0.3, "wood")
	_plane("Sand", Vector3(48, 0.02, 12), Vector2(5.5, 5.5), Color(0.85, 0.76, 0.52))

	# Climbing wall, 4 m and 1 m thick: a ledge grab from a standing jump, with a flat top.
	_box_from(g, "ClimbingWall", Vector3(54, 0, 2), Vector3(60, 4, 3), "orange")
	var hold_colors := [Color(0.9, 0.2, 0.3), Color(0.2, 0.7, 0.3), Color(0.2, 0.4, 0.9), Color(0.95, 0.85, 0.2)]
	for i in 18:
		var hx := 54.4 + fmod(i * 2.17, 5.2)
		var hy := 0.4 + fmod(i * 0.73, 3.3)
		_box_mesh("Hold%d" % i, Vector3(hx, hy, 3.04), Vector3(0.14, 0.1, 0.08), hold_colors[i % 4])

	# Roundabout (0.35 m) and seesaw.
	_cylinder(g, "Roundabout", 36, 0, 1.5, 0.35, "red")
	_block(g, "SeesawPivot", 40, 3, 0.3, 0.4, 0.4, "metal")
	var plank := _block(g, "SeesawPlank", 40, 3, 4, 0.4, 0.1, "blue", 0.4)
	plank.rotation_degrees.z = 11.0


## South: a skatepark between the high line and the south wall.
func _skatepark() -> void:
	var g := _group("Skatepark")

	# Skate ledges at 0.5, 0.8 and 1.1 m, just off the high line.
	for i in 3:
		_block(g, "SkateLedge%d" % i, -8 + 6 * i, 31, 4, 0.6, 0.5 + 0.3 * i, "stone")

	# Funbox: 1.2 m (vault onto) with kickers both ways.
	_block(g, "Funbox", 2, 42, 6, 6, 1.2, "pavement")
	_wedge(g, "KickerWest", -2.5, 42, 3, 6, 1.2, "east", "pavement")
	_wedge(g, "KickerEast", 6.5, 42, 3, 6, 1.2, "west", "pavement")

	# A 3 m ridge with 60° sides, too steep to stand on: slide down it, or try to strafe along it.
	var half := 3.0 / tan(deg_to_rad(60.0))
	_prism(g, "Ridge", PackedVector2Array([Vector2(-half, 0), Vector2(half, 0), Vector2(0, 3)]),
		24, Vector3(26, 0, 33), -90, "block")

	# Mega ramp: a 6 m tower with a ladder, and a 30° ramp down toward the funbox.
	_block(g, "MegaRampTower", 36, 47, 4, 6, 6, "pavement")
	var run := 6.0 / tan(deg_to_rad(30.0))
	_wedge(g, "MegaRamp", 34 - run / 2, 47, run, 6, 6, "east", "pavement")
	_ladder("MegaRampLadder", 38, 47, 6, "east")

	# Runway: 68 m flat to build bunny-hop speed, with 0.6 m hurdles every 8 m to hop or vault.
	_plane("Runway", Vector3(-6, 0.02, 56), Vector2(68, 5), Color(0.5, 0.52, 0.56))
	for i in 8:
		_block(g, "Hurdle%d" % i, -36 + 8 * i, 56, 0.3, 4, 0.6, "block")

	# Bus stop (SW): grab the shelter roof (2.6 m), run and jump onto the bus (3.2 m).
	_box_from(g, "BusShelterBack", Vector3(-56, 0, 35), Vector3(-52, 2.45, 35.15), "metal")
	_box_from(g, "BusShelterRoof", Vector3(-56, 2.45, 35), Vector3(-52, 2.6, 37.5), "metal")
	_box_from(g, "Bus", Vector3(-58, 0, 40), Vector3(-46, 3.2, 42.5), "yellow")


## South-east: concrete pillars 1–3 m high, 2.4 m square, 4.4 m apart across and 4.7 m along (gaps 2–2.3 m), for
## precision jumps. Along a column, neighbours differ by at most 1 m, so every step up is a plain jump.
## The pads are as small as they can be: a vault or a running jump carries about 2 m onto them,
## so a smaller one is overshot unless the player brakes; at run speed a hop lands ≈ 4.8 m
## further on, so the hop line (all one height) can be chained by bunny hopping.
func _pillar_field() -> void:
	var g := _group("PillarField")
	# One column per kind of line, north to south.
	var columns := [
		[1.0, 1.5, 2.0, 2.5, 3.0, 2.5, 2.0], # staircase up and down
		[2.0, 2.0, 2.0, 2.0, 2.0, 2.0, 2.0], # hop line: all one height
		[1.5, 2.5, 1.5, 2.5, 1.5, 2.5, 1.5], # zig-zag
		[3.0, 2.5, 2.0, 1.5, 1.0, 1.5, 2.0], # down and up again
	]
	for i in columns.size():
		for j in columns[i].size():
			_block(g, "Pillar%d_%d" % [i, j], 46 + 4.4 * i, 33 + 4.7 * j, 2.4, 2.4, columns[i][j], "stone")


func _player_and_hud() -> void:
	var hud := _add(level, CanvasLayer.new(), "HUD")
	var label_settings := LabelSettings.new()
	label_settings.font_size = 24
	label_settings.outline_size = 6
	label_settings.outline_color = Color.BLACK

	var speed := Label.new()
	_add(hud, speed, "SpeedLabel")
	speed.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	speed.offset_left = -100
	speed.offset_top = -120
	speed.offset_right = 100
	speed.offset_bottom = -50
	speed.grow_horizontal = Control.GROW_DIRECTION_BOTH
	speed.grow_vertical = Control.GROW_DIRECTION_BEGIN
	speed.text = "0 u/s"
	speed.label_settings = label_settings
	speed.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER

	var prompt := Label.new()
	_add(hud, prompt, "VaultPrompt")
	prompt.visible = false
	prompt.set_anchors_preset(Control.PRESET_CENTER)
	prompt.offset_left = -200
	prompt.offset_top = 60
	prompt.offset_right = 200
	prompt.offset_bottom = 100
	prompt.grow_horizontal = Control.GROW_DIRECTION_BOTH
	prompt.grow_vertical = Control.GROW_DIRECTION_BOTH
	prompt.text = "Press [Space] to Vault"
	prompt.label_settings = label_settings
	prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER

	# Added after the HUD so the exported label references resolve when packing.
	var player := (load(PLAYER) as PackedScene).instantiate(PackedScene.GEN_EDIT_STATE_INSTANCE) as Node3D
	level.add_child(player)
	player.owner = level
	player.name = "Player"
	player.position = SPAWN
	player.set("SpeedLabel", speed)
	player.set("VaultPrompt", prompt)
	level.move_child(player, hud.get_index())


# --- Building blocks ---------------------------------------------------------

func _add(parent: Node, node: Node, name: String) -> Node:
	node.name = name
	parent.add_child(node)
	node.owner = level
	return node


func _group(name: String) -> CSGCombiner3D:
	var g := CSGCombiner3D.new()
	g.use_collision = true
	return _add(level, g, name) as CSGCombiner3D


func _mat(key: String) -> Material:
	if not _mats.has(key):
		var c: Color = COLORS[key]
		var m := ShaderMaterial.new()
		m.shader = load(GRID)
		m.set_shader_parameter("base_color", c)
		m.set_shader_parameter("line_color", c.darkened(0.45))
		m.set_shader_parameter("cell_size", 1.0)
		m.set_shader_parameter("line_width", 0.03)
		m.set_shader_parameter("major_every", 8)
		_mats[key] = m
	return _mats[key]


func _flat(color: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.roughness = 0.85
	if color.a < 1.0:
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	return m


## A box standing on `base`, centred on (x, z), `sx` along x and `sz` along z before turning by `yaw` degrees.
func _block(parent: Node, name: String, x: float, z: float, sx: float, sz: float, h: float,
		mat: String, base := 0.0, yaw := 0.0) -> CSGBox3D:
	var b := CSGBox3D.new()
	b.size = Vector3(sx, h, sz)
	b.position = Vector3(x, base + h * 0.5, z)
	b.rotation_degrees.y = yaw
	b.material = _mat(mat)
	return _add(parent, b, name) as CSGBox3D


## An axis-aligned box between two corners.
func _box_from(parent: Node, name: String, a: Vector3, b: Vector3, mat: String) -> CSGBox3D:
	var size := (b - a).abs()
	var centre := (a + b) * 0.5
	return _block(parent, name, centre.x, centre.z, size.x, size.z, size.y, mat, centre.y - size.y * 0.5)


## A deck between two corners on a thin post at each corner.
func _platform(parent: Node, name: String, a: Vector3, b: Vector3, mat: String) -> void:
	_box_from(parent, name, a, b, mat)
	for x in [a.x + 0.1, b.x - 0.1]:
		for z in [a.z + 0.1, b.z - 0.1]:
			_box_from(parent, "%sPost%d%d" % [name, int(x > (a.x + b.x) / 2), int(z > (a.z + b.z) / 2)],
				Vector3(x - 0.1, 0, z - 0.1), Vector3(x + 0.1, a.y, z + 0.1), "metal")


## A polygon in the local XY plane, extruded `depth` along local Z centred on `origin`, turned by `yaw` degrees.
func _prism(parent: Node, name: String, polygon: PackedVector2Array, depth: float, origin: Vector3,
		yaw: float, mat: String) -> CSGPolygon3D:
	var p := CSGPolygon3D.new()
	p.polygon = polygon
	p.depth = depth
	p.rotation_degrees.y = yaw
	# CSGPolygon3D extrudes from z = 0 to z = −depth.
	p.position = origin + Basis(Vector3.UP, deg_to_rad(yaw)) * Vector3(0, 0, depth * 0.5)
	p.material = _mat(mat)
	return _add(parent, p, name) as CSGPolygon3D


## A ramp centred on (x, z), rising toward `rise` (north = −Z, south = +Z, east = +X, west = −X)
## from `base` to `base + height` over `length`, `width` across.
func _wedge(parent: Node, name: String, x: float, z: float, length: float, width: float, height: float,
		rise: String, mat: String, base := 0.0) -> CSGPolygon3D:
	var yaw: float = {"east": 0.0, "north": 90.0, "west": 180.0, "south": -90.0}[rise]
	var poly := PackedVector2Array([Vector2(-length / 2, 0), Vector2(length / 2, 0), Vector2(length / 2, height)])
	return _prism(parent, name, poly, width, Vector3(x, base, z), yaw, mat)


func _cylinder(parent: Node, name: String, x: float, z: float, r: float, h: float, mat: String,
		base := 0.0) -> CSGCylinder3D:
	var c := CSGCylinder3D.new()
	c.radius = r
	c.height = h
	c.sides = CYLINDER_SIDES
	c.position = Vector3(x, base + h * 0.5, z)
	# Turned half a side, so a flat side (not a corner) faces each axis: walking straight at a
	# corner along an axis finds no vault.
	c.rotation_degrees.y = 180.0 / CYLINDER_SIDES
	c.material = _mat(mat)
	return _add(parent, c, name) as CSGCylinder3D


## A tube standing on the ground: a cylinder with a narrower one cut out of it.
func _ring(parent: Node, name: String, x: float, z: float, r_out: float, r_in: float, h: float,
		mat: String) -> CSGCombiner3D:
	var g := _add(parent, CSGCombiner3D.new(), name) as CSGCombiner3D
	g.position = Vector3(x, h * 0.5, z)
	var outer := _cylinder(g, "Outer", 0, 0, r_out, h, mat)
	outer.position = Vector3.ZERO
	var inner := _cylinder(g, "Inner", 0, 0, r_in, h + 0.2, mat)
	inner.position = Vector3.ZERO
	inner.operation = CSGShape3D.OPERATION_SUBTRACTION
	return g


func _container(parent: Node, x: float, z: float, length: float, tier: int, yaw := 0.0) -> void:
	var color: String = CONTAINER_COLORS[_container_count % CONTAINER_COLORS.size()]
	_container_count += 1
	_block(parent, "Container%d" % _container_count, x, z, length, 2.4, 2.6, color, 2.6 * tier, yaw)


func _picnic_table(parent: Node, name: String, x: float, z: float, yaw: float) -> void:
	var g := _add(parent, CSGCombiner3D.new(), name) as CSGCombiner3D
	g.position = Vector3(x, 0, z)
	g.rotation_degrees.y = yaw
	_block(g, "Top", 0, 0, 1.8, 0.8, 0.06, "wood", 0.72)
	for lx in [-0.8, 0.8]:
		_block(g, "Leg%d" % int(lx > 0), lx, 0, 0.08, 0.7, 0.72, "wood")


## A solid trunk with a canopy that is only for show.
func _tree(parent: Node, name: String, x: float, z: float) -> void:
	_cylinder(parent, name, x, z, 0.25, 3.5, "wood")
	var canopy := SphereMesh.new()
	canopy.radius = 1.9
	canopy.height = 3.4
	canopy.material = _flat(Color(0.25, 0.45, 0.2))
	_mesh(name + "Canopy", canopy, Vector3(x, 4.3, z))


# --- Decoration: meshes without collision --------------------------------------

func _mesh(name: String, mesh: Mesh, pos: Vector3) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	m.mesh = mesh
	m.position = pos
	return _add(decor, m, name) as MeshInstance3D


func _plane(name: String, pos: Vector3, size: Vector2, color: Color) -> void:
	var p := PlaneMesh.new()
	p.size = size
	p.material = _flat(color)
	var m := _mesh(name, p, pos)
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _box_mesh(name: String, pos: Vector3, size: Vector3, color: Color) -> void:
	var b := BoxMesh.new()
	b.size = size
	b.material = _flat(color)
	_mesh(name, b, pos)


func _cylinder_mesh(name: String, pos: Vector3, r: float, h: float, color: Color) -> void:
	var c := CylinderMesh.new()
	c.top_radius = r
	c.bottom_radius = r
	c.height = h
	c.material = _flat(color)
	_mesh(name, c, pos)


## A ladder from `base` up `height`, against a face at (x, z) whose outward normal points `facing`.
func _ladder(name: String, x: float, z: float, height: float, facing: String, base := 0.0,
		width := 0.6, color := Color(0.55, 0.38, 0.2)) -> void:
	var normal: Vector3 = {"north": Vector3.FORWARD, "south": Vector3.BACK, "east": Vector3.RIGHT, "west": Vector3.LEFT}[facing]
	var l := StaticBody3D.new()
	l.set_script(load(LADDER))
	_add(ladders, l, name)
	l.set("Height", height)
	l.set("Width", width)
	l.set("Color", color)
	# The ladder is 0.1 m deep: its back touches the face.
	l.position = Vector3(x, base, z) + normal * 0.05
	l.rotation_degrees.y = 90.0 if facing == "east" or facing == "west" else 0.0
