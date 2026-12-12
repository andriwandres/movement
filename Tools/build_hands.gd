# Builds the first-person hands asset, res://Scenes/Hands.tscn (docs/hands.md):
# both hands and forearms from primitive meshes, jointed fingers, and their animations.
#
# Run from the project folder after building the C# project:
#   godot --headless --script res://Tools/build_hands.gd
# This overwrites Scenes/Hands.tscn, including any changes made to it in the editor.
#
# Hand space (right hand; the left one is mirrored across X): the wrist is at the origin,
# the fingers point along -Z, the back of the hand faces +Y and the thumb is on the -X side.
# Rotations are Euler angles in degrees (Godot's YXZ order); a negative X angle curls a finger.
extends SceneTree

const OUT := "res://Scenes/Hands.tscn"
const SCRIPT := "res://Scripts/Viewmodel/ViewmodelHands.cs"

const SKIN := Color(0.85, 0.64, 0.5)
const NAIL := Color(0.93, 0.78, 0.72)
const SLEEVE := Color(0.13, 0.16, 0.22)
const CUFF := Color(0.08, 0.09, 0.11)

## Where the sleeve starts along the arm; must match ViewmodelHands.SleeveStart.
const SLEEVE_START := 0.07

const FINGERS := {
	"Index": {"knuckle": Vector3(-0.027, 0.002, -0.09), "lengths": [0.042, 0.025, 0.021], "radius": 0.0095},
	"Middle": {"knuckle": Vector3(-0.008, 0.003, -0.095), "lengths": [0.046, 0.029, 0.023], "radius": 0.0098},
	"Ring": {"knuckle": Vector3(0.012, 0.002, -0.091), "lengths": [0.043, 0.027, 0.022], "radius": 0.0092},
	"Pinky": {"knuckle": Vector3(0.03, 0.0, -0.082), "lengths": [0.034, 0.021, 0.019], "radius": 0.0082},
}
const THUMB := {"knuckle": Vector3(-0.03, -0.008, -0.022), "lengths": [0.042, 0.032, 0.027], "radius": 0.0125}

# --- Poses -----------------------------------------------------------------
# A finger pose is [knuckle (curl, spread), middle curl, tip curl];
# the thumb's first joint takes a full rotation (x, y, z) instead.

const RELAXED := {
	"Index": [Vector2(-30, 3), -38, -22],
	"Middle": [Vector2(-38, 0), -44, -26],
	"Ring": [Vector2(-44, -3), -48, -28],
	"Pinky": [Vector2(-50, -7), -50, -30],
	"Thumb": [Vector3(-32, 14, -50), -18, -26],
}
## Breathing in: the fingers curl a little more.
const RELAXED_IN := {
	"Index": [Vector2(-34, 3), -41, -24],
	"Middle": [Vector2(-42, 0), -47, -28],
	"Ring": [Vector2(-48, -3), -51, -30],
	"Pinky": [Vector2(-54, -7), -53, -32],
	"Thumb": [Vector3(-34, 12, -50), -20, -28],
}
## Reaching for the edge: fingers opening and spreading.
const OPEN := {
	"Index": [Vector2(-6, 9), -8, -4],
	"Middle": [Vector2(-6, 0), -8, -4],
	"Ring": [Vector2(-8, -8), -10, -5],
	"Pinky": [Vector2(-10, -15), -10, -6],
	"Thumb": [Vector3(-8, 50, -15), -4, -6],
}
## Flat on the obstacle's top, spread for grip.
const FLAT := {
	"Index": [Vector2(3, 8), -2, 0],
	"Middle": [Vector2(3, 0), -2, 0],
	"Ring": [Vector2(3, -7), -2, 0],
	"Pinky": [Vector2(3, -14), -2, 0],
	"Thumb": [Vector3(-4, 58, -8), 0, -4],
}
## Pushing off: the palm lifts (PUSH_TILT) while the fingers stay flat on the top.
const PUSH_TILT := 28.0
const PUSH := {
	"Index": [Vector2(PUSH_TILT, 8), -4, -2],
	"Middle": [Vector2(PUSH_TILT, 0), -4, -2],
	"Ring": [Vector2(PUSH_TILT, -7), -4, -2],
	"Pinky": [Vector2(PUSH_TILT, -14), -4, -2],
	"Thumb": [Vector3(10, 58, -8), 0, -4],
}

## Default hand pose in camera space (right hand): low in the corner, thumb up, fingers loosely curled.
const BASE_POS := Vector3(0.2, -0.23, -0.32)
const BASE_ROT := Vector3(18, 6, -18)

## Planted pose relative to the edge (x right along the edge, y up, -z across the top).
const PLANT_POS := Vector3(0.22, 0.017, -0.05)
const PLANT_ROT := Vector3(0, -16, 0)
## Knuckles from the wrist, the pivot of the push.
const PUSH_PIVOT := 0.09

## Hooked over a ladder rung (with GRIP_ROT): the first segments lie across its top,
## the rest curl down its far side and back underneath; the thumb closes below it.
const GRIP := {
	"Index": [Vector2(-60, 4), -60, -35],
	"Middle": [Vector2(-62, 0), -60, -36],
	"Ring": [Vector2(-62, -3), -60, -36],
	"Pinky": [Vector2(-64, -6), -58, -34],
	"Thumb": [Vector3(-40, 30, -40), -25, -20],
}

## Ladder climbing, hand over hand. In one cycle the camera rises CLIMB_STRIDE and each hand moves
## one stride up the ladder: the right hand first, the left half a cycle later, so one hand grabs
## every half stride (every second rung at the usual 0.3 m spacing).
## ViewmodelHands sets the time from the camera's height, so the hands keep pace with the climb.
## Must match ViewmodelHands.ClimbStride.
const CLIMB_STRIDE := 1.2
## Share of a cycle a hand takes to reach up to its next rung; under 0.5, so both hands hold on in between.
const CLIMB_REACH := 0.35
## Camera height above the ladder frame's origin at time 0, when the right hand lets go of its rung.
## A hand catches its next rung CLIMB_STRIDE * (1 - CLIMB_REACH) - CLIMB_EYE above the eye.
## Must match ViewmodelHands.ClimbEyeHeight.
const CLIMB_EYE := 0.45
## Ladder frame (PlantFrame while climbing): x along the rungs, y up, -z into the ladder.
## The origin is on the rung the right hand holds at time 0, the left hand's is half a stride up.
## Hands this far either side of the frame's centre.
const GRIP_X := 0.15
## Gripping: fingers up and over the rung, back of the hand toward the player, turned a little inward.
const GRIP_ROT := Vector3(65, 8, 0)
## The rung's centre in hand space while gripping: in the crease below the knuckles, on the palm side.
## The wrist ends up below the rung by the y of this turned by GRIP_ROT; must match ViewmodelHands.GripRise.
const RUNG_IN_HAND := Vector3(0, -0.036, -0.078)
## Distance from the camera to the rungs while climbing; only for the camera-space stand-in keys.
const CLIMB_RUNG_DISTANCE := 0.455

## Crawling, hand over hand along the floor. ViewmodelHands moves the hands in the world and sets the
## time from the distance crawled; one cycle is one stride, in which the right hand steps during the
## first CRAWL_REACH of the cycle and the left from half a cycle on. Must match ViewmodelHands.CrawlStepPhase.
const CRAWL_REACH := 0.35
## Lifted off the floor during a step: fingers loosely curled, slightly spread.
const LIFTED := {
	"Index": [Vector2(-14, 5), -16, -8],
	"Middle": [Vector2(-16, 0), -18, -9],
	"Ring": [Vector2(-18, -5), -20, -10],
	"Pinky": [Vector2(-20, -10), -20, -10],
	"Thumb": [Vector3(-12, 40, -20), -8, -10],
}
## Camera-space stand-in for a crawling stride (only seen in the editor and while blending in):
## a hand on the floor ahead of a crouched camera, moving CRAWL_STAND_IN_STRIDE per cycle.
const CRAWL_STAND_IN := Vector3(0.22, -0.69, -0.65)
const CRAWL_STAND_IN_STRIDE := 0.7
## Flat on the floor, fingers turned outward like the vault plant.
const CRAWL_ROT := Vector3(0, -16, 0)

## Running: the arms pump alternately, each hand swinging forward and up toward the middle of the view
## with the fingers loosely closed, then back down and out of view, the left half a cycle after the right.
## ViewmodelHands sets the time from the distance run; one cycle is two steps (ViewmodelHands.RunStride).
## Right-hand keys [position, rotation, fingers] at quarter cycles; the vertical bob is baked in, lowest
## at the ends of the swing (foot strikes) and highest while passing the middle.
const RUN_FIST := {
	"Index": [Vector2(-42, 2), -52, -30],
	"Middle": [Vector2(-48, 0), -56, -32],
	"Ring": [Vector2(-54, -2), -58, -34],
	"Pinky": [Vector2(-60, -5), -60, -35],
	"Thumb": [Vector3(-30, 10, -45), -22, -28],
}
const RUN_KEYS := [
	# Forward and up, toward the middle of the view, thumb up and the palm turned in.
	[Vector3(0.12, -0.17, -0.38), Vector3(22, 18, -84), RUN_FIST],
	# Passing the middle on the way back, a little higher.
	[Vector3(0.21, -0.215, -0.31), Vector3(10, 10, -68), RUN_FIST],
	# Back, low and out to the side, below the view.
	[Vector3(0.28, -0.42, -0.13), Vector3(-22, -6, -55), RELAXED],
	# Passing the middle on the way forward, a little lower and further in.
	[Vector3(0.19, -0.235, -0.33), Vector3(6, 12, -70), RELAXED],
]

## Ledge grab and climb. ViewmodelHands sets the time from the climb's progress: the catch is played
## over [0, LEDGE_CAUGHT], the pull-up over [LEDGE_CAUGHT, LEDGE_PULLED], the mantle over
## [LEDGE_PULLED, LEDGE_RELEASED]; after that the animation runs on by itself back to the idle pose.
## Must match ViewmodelHands.LedgeCaughtTime, LedgePulledTime and LedgeReleasedTime.
const LEDGE_CAUGHT := 0.15
const LEDGE_PULLED := 0.65
const LEDGE_RELEASED := 0.95
## Ledge frame (PlantFrame while climbing a ledge): x along the edge, y up, -z across the top.
## Hanging: the palm runs up the face, back of the hand toward the player, with the knuckles on the
## corner and the fingers folded over it onto the top; the thumb presses against the face.
const LEDGE_HANG_POS := Vector3(0.24, -0.072, 0.05)
const LEDGE_HANG_ROT := Vector3(60, -6, 0)
const LEDGE_HANG := {
	"Index": [Vector2(-58, 6), -22, -10],
	"Middle": [Vector2(-60, 0), -22, -10],
	"Ring": [Vector2(-62, -5), -22, -10],
	"Pinky": [Vector2(-64, -10), -20, -10],
	"Thumb": [Vector3(-30, 25, -30), -15, -10],
}
## Pulled up: pressing down flat on the top, the body above the hands.
const LEDGE_PRESS_POS := Vector3(0.22, 0.017, -0.03)
const LEDGE_PRESS_ROT := Vector3(0, -14, 0)

var hands: Node3D
var _mats := {}


func _initialize() -> void:
	hands = Node3D.new()
	hands.name = "Hands"
	hands.set_script(load(SCRIPT))

	for side in ["Right", "Left"]:
		_build_hand(side, 1.0 if side == "Right" else -1.0)

	var plant_frame := _add(hands, Node3D.new(), "PlantFrame") as Node3D
	# Only a stand-in in the editor; at runtime it is placed on the obstacle's edge.
	plant_frame.position = Vector3(0, -0.6, -0.5)
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		var plant := _add(plant_frame, Node3D.new(), side + "Plant") as Node3D
		plant.position = _mp(PLANT_POS, s)
		plant.rotation_degrees = _mr(PLANT_ROT, s)

	var player := AnimationPlayer.new()
	_add(hands, player, "AnimationPlayer")
	var library := AnimationLibrary.new()
	library.add_animation("RESET", _reset_animation())
	library.add_animation("idle", _idle_animation())
	library.add_animation("vault", _vault_animation())
	library.add_animation("climb", _climb_animation())
	library.add_animation("ledge", _ledge_animation())
	library.add_animation("crawl", _crawl_animation())
	library.add_animation("run", _run_animation())
	library.add_animation("backflip", _backflip_animation())
	library.add_animation("frontflip", _frontflip_animation())
	library.add_animation("sideflip_right", _sideflip_animation("Right"))
	library.add_animation("sideflip_left", _sideflip_animation("Left"))
	player.add_animation_library("", library)
	player.autoplay = "idle"

	var scene := PackedScene.new()
	var err := scene.pack(hands)
	if err == OK:
		err = ResourceSaver.save(scene, OUT)
	print("Saved %s: %s" % [OUT, error_string(err)])
	hands.free()
	quit(0 if err == OK else 1)


# --- Model -----------------------------------------------------------------

func _build_hand(side: String, s: float) -> void:
	var hand := _add(hands, Node3D.new(), side + "Hand") as Node3D
	hand.position = _mp(BASE_POS, s)
	hand.rotation_degrees = _mr(BASE_ROT, s)

	# Palm: a flattened capsule; the thenar pad at the base of the thumb.
	_capsule(hand, "Palm", 0.043, 0.112, Transform3D(_along_z(Vector3(1, 1, 0.36)), Vector3(0, 0, -0.047)), "skin")
	var thenar := _sphere(hand, "Thenar", 0.021, "skin")
	thenar.transform = Transform3D(Basis.from_scale(Vector3(1.0, 0.62, 1.3)), _mp(Vector3(-0.022, -0.007, -0.03), s))

	for finger in FINGERS:
		var f: Dictionary = FINGERS[finger]
		_build_finger(hand, finger, _mp(f.knuckle, s), f.lengths, f.radius)
	_build_finger(hand, "Thumb", _mp(THUMB.knuckle, s), THUMB.lengths, THUMB.radius)

	# Forearm along +Z; ViewmodelHands aims it at the shoulder and stretches the sleeve.
	var arm := _add(hand, Node3D.new(), "Arm") as Node3D
	_capsule(arm, "Forearm", 0.028, 0.16, Transform3D(_along_z(Vector3(1, 1, 0.78)), Vector3(0, 0, 0.06)), "skin")
	_cylinder(arm, "Cuff", 0.045, 0.03, Transform3D(_along_z(Vector3.ONE), Vector3(0, 0, SLEEVE_START + 0.012)), "cuff")
	var sleeve := _add(arm, Node3D.new(), "Sleeve") as Node3D
	sleeve.position = Vector3(0, 0, SLEEVE_START)
	sleeve.scale = Vector3(1, 1, 0.4)
	_cylinder(sleeve, "Mesh", 0.042, 1.0, Transform3D(_along_z(Vector3.ONE), Vector3(0, 0, 0.5)), "sleeve")

	_apply_fingers(hand, RELAXED, s)


func _build_finger(hand: Node3D, finger: String, knuckle: Vector3, lengths: Array, radius: float) -> void:
	var parent: Node3D = hand
	var r := radius
	for i in 3:
		var joint := _add(parent, Node3D.new(), "%s%d" % [finger, i + 1]) as Node3D
		joint.position = knuckle if i == 0 else Vector3(0, 0, -lengths[i - 1])
		var length: float = lengths[i]
		_capsule(joint, "Mesh", r, length + r * 1.2, Transform3D(_along_z(Vector3.ONE), Vector3(0, 0, -length * 0.5)), "skin")
		if i == 2:
			var nail := _box(joint, "Nail", Vector3(r * 1.25, r * 0.3, length * 0.6), "nail")
			nail.position = Vector3(0, r * 0.78, -length * 0.62)
		parent = joint
		r *= 0.9


## Capsules and cylinders run along Y; this lays them along Z, scaled in their own frame first.
func _along_z(scale: Vector3) -> Basis:
	return Basis(Vector3.RIGHT, PI / 2) * Basis.from_scale(scale)


func _capsule(parent: Node3D, name: String, radius: float, height: float, xform: Transform3D, mat: String) -> MeshInstance3D:
	var mesh := CapsuleMesh.new()
	mesh.radius = radius
	mesh.height = maxf(height, radius * 2.0)
	mesh.radial_segments = 20
	mesh.rings = 6
	return _mesh(parent, name, mesh, xform, mat)


func _cylinder(parent: Node3D, name: String, radius: float, height: float, xform: Transform3D, mat: String) -> MeshInstance3D:
	var mesh := CylinderMesh.new()
	mesh.top_radius = radius
	mesh.bottom_radius = radius
	mesh.height = height
	mesh.radial_segments = 24
	mesh.rings = 1
	return _mesh(parent, name, mesh, xform, mat)


func _sphere(parent: Node3D, name: String, radius: float, mat: String) -> MeshInstance3D:
	var mesh := SphereMesh.new()
	mesh.radius = radius
	mesh.height = radius * 2.0
	mesh.radial_segments = 16
	mesh.rings = 8
	return _mesh(parent, name, mesh, Transform3D.IDENTITY, mat)


func _box(parent: Node3D, name: String, size: Vector3, mat: String) -> MeshInstance3D:
	var mesh := BoxMesh.new()
	mesh.size = size
	return _mesh(parent, name, mesh, Transform3D.IDENTITY, mat)


func _mesh(parent: Node3D, name: String, mesh: PrimitiveMesh, xform: Transform3D, mat: String) -> MeshInstance3D:
	mesh.material = _material(mat)
	var instance := MeshInstance3D.new()
	instance.mesh = mesh
	instance.transform = xform
	# Viewmodel shadows land in odd places; the hands neither cast nor need them.
	instance.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return _add(parent, instance, name) as MeshInstance3D


func _material(key: String) -> StandardMaterial3D:
	if not _mats.has(key):
		var m := StandardMaterial3D.new()
		match key:
			"skin":
				m.albedo_color = SKIN
				m.roughness = 0.55
				m.rim_enabled = true
				m.rim = 0.25
				m.rim_tint = 0.6
			"nail":
				m.albedo_color = NAIL
				m.roughness = 0.3
			"sleeve":
				m.albedo_color = SLEEVE
				m.roughness = 0.9
			"cuff":
				m.albedo_color = CUFF
				m.roughness = 0.85
		_mats[key] = m
	return _mats[key]


func _add(parent: Node, node: Node, name: String) -> Node:
	node.name = name
	parent.add_child(node)
	node.owner = hands
	return node


# --- Mirroring -------------------------------------------------------------

## Position for side s (1 right, -1 left).
func _mp(v: Vector3, s: float) -> Vector3:
	return Vector3(v.x * s, v.y, v.z)


## Euler rotation (degrees) for side s: mirroring across X flips the Y and Z angles.
func _mr(v: Vector3, s: float) -> Vector3:
	return Vector3(v.x, v.y * s, v.z * s)


func _q(euler_deg: Vector3) -> Quaternion:
	return Quaternion.from_euler(euler_deg * (PI / 180.0))


func _finger_rotations(pose: Dictionary, finger: String, s: float) -> Array:
	var p: Array = pose[finger]
	var first: Vector3
	if p[0] is Vector2:
		first = Vector3(p[0].x, p[0].y, 0)
	else:
		first = p[0]
	return [_mr(first, s), Vector3(p[1], 0, 0), Vector3(p[2], 0, 0)]


func _finger_path(side: String, finger: String, joint: int) -> String:
	var path := side + "Hand"
	for i in joint + 1:
		path += "/%s%d" % [finger, i + 1]
	return path


func _apply_fingers(hand: Node3D, pose: Dictionary, s: float) -> void:
	for finger in pose:
		var rots := _finger_rotations(pose, finger, s)
		var joint: Node3D = hand
		for i in 3:
			joint = joint.get_node("%s%d" % [finger, i + 1])
			joint.rotation_degrees = rots[i]


# --- Animations ------------------------------------------------------------

## Keys for one hand: [time, ...] lists for each part; left-hand keys are mirrored and lag by `lag` seconds.
func _add_hand_tracks(anim: Animation, side: String, s: float, lag: float,
		hand_keys: Array, finger_keys: Array, plant_keys: Array) -> void:
	var pos := _track(anim, Animation.TYPE_POSITION_3D, side + "Hand")
	var rot := _track(anim, Animation.TYPE_ROTATION_3D, side + "Hand")
	for k in hand_keys:
		var t := _lagged(k[0], lag, anim.length)
		anim.position_track_insert_key(pos, t, _mp(k[1], s))
		anim.rotation_track_insert_key(rot, t, _q(_mr(k[2], s)))

	var fingers: Array = FINGERS.keys() + ["Thumb"]
	for finger in fingers:
		for j in 3:
			var track := _track(anim, Animation.TYPE_ROTATION_3D, _finger_path(side, finger, j))
			for k in finger_keys:
				var rots := _finger_rotations(k[1], finger, s)
				anim.rotation_track_insert_key(track, _lagged(k[0], lag, anim.length), _q(rots[j]))

	if plant_keys.is_empty():
		return
	var ppos := _track(anim, Animation.TYPE_POSITION_3D, "PlantFrame/%sPlant" % side)
	var prot := _track(anim, Animation.TYPE_ROTATION_3D, "PlantFrame/%sPlant" % side)
	for k in plant_keys:
		var t := _lagged(k[0], lag, anim.length)
		anim.position_track_insert_key(ppos, t, _mp(k[1], s))
		anim.rotation_track_insert_key(prot, t, _q(_mr(k[2], s)))


func _lagged(t: float, lag: float, length: float) -> float:
	# Keys up to the plant, and the last key, stay put: both hands plant together,
	# and the animation ends in its rest pose.
	if t <= HOLD or t >= length:
		return t
	return minf(t + lag, length)


func _track(anim: Animation, type: Animation.TrackType, path: String) -> int:
	var track := anim.add_track(type)
	anim.track_set_path(track, NodePath(path))
	anim.track_set_interpolation_type(track, Animation.INTERPOLATION_CUBIC)
	return track


func _weight_track(anim: Animation, keys: Array) -> void:
	var track := anim.add_track(Animation.TYPE_VALUE)
	anim.track_set_path(track, NodePath(".:PlantWeight"))
	anim.value_track_set_update_mode(track, Animation.UPDATE_CONTINUOUS)
	for k in keys:
		# Ease in and out between keys.
		anim.track_insert_key(track, k[0], k[1], -2.0)


func _base_hand() -> Array:
	return [BASE_POS, BASE_ROT]


func _reset_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 0.001
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		_add_hand_tracks(anim, side, s, 0.0, [[0.0, BASE_POS, BASE_ROT]], [[0.0, RELAXED]],
			[[0.0, PLANT_POS, PLANT_ROT]])
	_weight_track(anim, [[0.0, 0.0]])
	return anim


func _idle_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 3.2
	anim.loop_mode = Animation.LOOP_LINEAR
	var breath_pos := BASE_POS + Vector3(0, -0.005, 0.003)
	var breath_rot := BASE_ROT + Vector3(-2.0, 1.0, 1.5)
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		_add_hand_tracks(anim, side, s, 0.0,
			[[0.0, BASE_POS, BASE_ROT], [1.5, breath_pos, breath_rot], [3.2, BASE_POS, BASE_ROT]],
			[[0.0, RELAXED], [1.6, RELAXED_IN], [3.2, RELAXED]],
			[])
	_weight_track(anim, [[0.0, 0.0]])
	return anim


## Times in seconds. The hands are planted at PLANTED; the animation waits at HOLD
## (ViewmodelHands.PlantHoldTime) until the player's feet clear the top, then pushes off.
const PLANTED := 0.045
const HOLD := 0.05
const PUSHED := 0.11
const RELEASED := 0.24


func _vault_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 0.55

	var push_up := PUSH_PIVOT * sin(deg_to_rad(PUSH_TILT))
	var push_back := PUSH_PIVOT * (1.0 - cos(deg_to_rad(PUSH_TILT)))

	# Camera space. While PlantWeight is 1 these only show in the editor, as a stand-in
	# for a waist-high obstacle; in game the planted pose below takes over.
	var hand_keys := [
		[0.0, BASE_POS, BASE_ROT],
		[0.025, Vector3(0.2, -0.33, -0.45), Vector3(-20, 0, -10)],
		[PLANTED, Vector3(0.18, -0.55, -0.55), Vector3(0, -12, 0)],
		[HOLD, Vector3(0.18, -0.56, -0.53), Vector3(0, -12, 0)],
		[PUSHED, Vector3(0.18, -0.7, -0.3), Vector3(-PUSH_TILT, -12, 0)],
		# Swinging back up from below the view after letting go.
		[RELEASED, Vector3(0.22, -0.42, -0.15), Vector3(-10, 5, -20)],
		[0.38, Vector3(0.2, -0.215, -0.33), Vector3(21, 7, -20)],
		[0.55, BASE_POS, BASE_ROT],
	]
	var finger_keys := [
		[0.0, RELAXED],
		[0.025, OPEN],
		[PLANTED, FLAT],
		[HOLD, FLAT],
		[PUSHED, PUSH],
		[RELEASED, OPEN],
		[0.42, RELAXED],
		[0.55, RELAXED],
	]
	# Relative to the edge: flat on the top, then the heel lifts about the knuckles and the hand flicks off.
	var plant_keys := [
		[0.0, PLANT_POS, PLANT_ROT],
		[HOLD, PLANT_POS, PLANT_ROT],
		[PUSHED, PLANT_POS + Vector3(0, push_up, push_back), PLANT_ROT + Vector3(-PUSH_TILT, 0, 0)],
		[RELEASED, PLANT_POS + Vector3(0, 0.08, 0.05), PLANT_ROT + Vector3(-45, 0, 0)],
		[0.55, PLANT_POS + Vector3(0, 0.08, 0.05), PLANT_ROT + Vector3(-45, 0, 0)],
	]
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		# The left hand trails slightly, so the two do not move as one.
		_add_hand_tracks(anim, side, s, 0.0 if side == "Right" else 0.012, hand_keys, finger_keys, plant_keys)

	_weight_track(anim, [[0.0, 0.0], [PLANTED, 1.0], [PUSHED, 1.0], [RELEASED, 0.0], [0.55, 0.0]])
	return anim


## Ledge grab: the hands shoot up and hook over the edge, hold on while the body is pulled up past them,
## turning flat to press down on the top, then the heels lift as the body moves across and they flick off,
## coming back up into the idle pose from below the view.
func _ledge_animation() -> Animation:
	var anim := Animation.new()
	anim.length = LEDGE_RELEASED + 0.3
	var mid := (LEDGE_CAUGHT + LEDGE_PULLED) * 0.5
	var pushed := LEDGE_PULLED + (LEDGE_RELEASED - LEDGE_PULLED) * 0.55

	var push_up := PUSH_PIVOT * sin(deg_to_rad(PUSH_TILT))
	var push_back := PUSH_PIVOT * (1.0 - cos(deg_to_rad(PUSH_TILT)))

	# Camera space. While PlantWeight is 1 these only show in the editor, as a stand-in for a ledge
	# just above the head; in game the ledge frame takes over.
	var hand_keys := [
		[0.0, BASE_POS, BASE_ROT],
		# Reaching up, fingers first.
		[LEDGE_CAUGHT * 0.5, Vector3(0.22, 0.05, -0.4), Vector3(60, 0, -10)],
		[LEDGE_CAUGHT, Vector3(0.24, 0.3, -0.45), LEDGE_HANG_ROT],
		[mid, Vector3(0.23, -0.05, -0.45), Vector3(12, -10, 0)],
		[LEDGE_PULLED, Vector3(0.22, -0.5, -0.4), LEDGE_PRESS_ROT],
		[pushed, Vector3(0.22, -0.65, -0.15), Vector3(-PUSH_TILT, -12, 0)],
		# Swinging back up from below the view after letting go.
		[LEDGE_RELEASED, Vector3(0.22, -0.42, -0.15), Vector3(-10, 5, -20)],
		[LEDGE_RELEASED + 0.15, Vector3(0.2, -0.215, -0.33), Vector3(21, 7, -20)],
		[LEDGE_RELEASED + 0.3, BASE_POS, BASE_ROT],
	]
	var finger_keys := [
		[0.0, RELAXED],
		[LEDGE_CAUGHT * 0.5, OPEN],
		[LEDGE_CAUGHT, LEDGE_HANG],
		[mid, LEDGE_HANG],
		[LEDGE_PULLED, FLAT],
		[pushed, PUSH],
		[LEDGE_RELEASED, OPEN],
		[LEDGE_RELEASED + 0.2, RELAXED],
		[LEDGE_RELEASED + 0.3, RELAXED],
	]
	# Relative to the edge: hooked over it, turning flat as the body comes up, then the heel lifts
	# about the knuckles and the hand flicks off.
	var plant_keys := [
		[0.0, LEDGE_HANG_POS, LEDGE_HANG_ROT],
		[mid, LEDGE_HANG_POS, LEDGE_HANG_ROT],
		[LEDGE_PULLED, LEDGE_PRESS_POS, LEDGE_PRESS_ROT],
		[pushed, LEDGE_PRESS_POS + Vector3(0, push_up, push_back), LEDGE_PRESS_ROT + Vector3(-PUSH_TILT, 0, 0)],
		[LEDGE_RELEASED, LEDGE_PRESS_POS + Vector3(0, 0.08, 0.05), LEDGE_PRESS_ROT + Vector3(-45, 0, 0)],
		[anim.length, LEDGE_PRESS_POS + Vector3(0, 0.08, 0.05), LEDGE_PRESS_ROT + Vector3(-45, 0, 0)],
	]
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		# The left hand trails slightly, so the two do not move as one.
		_add_hand_tracks(anim, side, s, 0.0 if side == "Right" else 0.015, hand_keys, finger_keys, plant_keys)

	_weight_track(anim, [[0.0, 0.0], [LEDGE_CAUGHT * 0.8, 1.0], [pushed, 1.0], [LEDGE_RELEASED, 0.0], [anim.length, 0.0]])
	return anim


## Seconds of wind-up before the launch; must match PlayerController.BackflipWindupTime.
const FLIP_WINDUP := 0.35

## Backflip. Wind-up: the hands turn sideways, thumbs up, and swing back behind the player's back.
## At the launch (FLIP_WINDUP) they thrust forward and up, through the view to overhead with spread
## fingers, and come back down into the idle pose.
## ViewmodelHands plays it stretched to the player's wind-up plus BackflipDuration.
func _backflip_animation() -> Animation:
	var anim := Animation.new()
	anim.length = FLIP_WINDUP + 0.75

	# Roll of -90 turns the hand sideways with the thumb up (mirrored for the left hand).
	var hand_keys := [
		[0.0, BASE_POS, BASE_ROT],
		# Sideways, thumbs up, still in front.
		[0.1, Vector3(0.2, -0.3, -0.3), Vector3(0, 4, -85)],
		# Behind the back, out of view: the wind-up ends and the player launches.
		[FLIP_WINDUP, Vector3(0.26, -0.6, 0.2), Vector3(-40, 0, -90)],
		# The thrust: scooping forward past the hips, then up through the view.
		[FLIP_WINDUP + 0.1, Vector3(0.22, -0.38, -0.3), Vector3(15, 2, -90)],
		[FLIP_WINDUP + 0.24, Vector3(0.16, 0.1, -0.5), Vector3(40, 0, -90)],
		# Overhead, fingers up.
		[FLIP_WINDUP + 0.34, Vector3(0.15, 0.22, -0.5), Vector3(55, 0, -90)],
		[FLIP_WINDUP + 0.45, Vector3(0.15, 0.23, -0.48), Vector3(58, 0, -88)],
		# Coming down again as the player lands.
		[FLIP_WINDUP + 0.6, Vector3(0.19, -0.08, -0.4), Vector3(25, 6, -50)],
		[FLIP_WINDUP + 0.75, BASE_POS, BASE_ROT],
	]
	var finger_keys := [
		[0.0, RELAXED],
		[0.1, RELAXED_IN],
		[FLIP_WINDUP, RELAXED_IN],
		[FLIP_WINDUP + 0.1, RELAXED],
		[FLIP_WINDUP + 0.24, OPEN],
		[FLIP_WINDUP + 0.45, OPEN],
		[FLIP_WINDUP + 0.62, RELAXED],
		[FLIP_WINDUP + 0.75, RELAXED],
	]
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		# The left hand trails slightly, so the two do not move as one.
		_add_hand_tracks(anim, side, s, 0.0 if side == "Right" else 0.015, hand_keys, finger_keys, [])

	_weight_track(anim, [[0.0, 0.0]])
	return anim


## Seconds of wind-up before a frontflip's launch; must match PlayerController.FrontflipWindupTime.
const FRONTFLIP_WINDUP := 0.2

## Frontflip. The hands swing back behind the player's back during the short wind-up and stay out
## of view through the launch, then come back to the idle pose. Played stretched to the player's
## wind-up plus FrontflipDuration.
func _frontflip_animation() -> Animation:
	var anim := Animation.new()
	anim.length = FRONTFLIP_WINDUP + 0.75
	var w := FRONTFLIP_WINDUP

	var hand_keys := [
		[0.0, BASE_POS, BASE_ROT],
		# Behind the back, out of view, at the launch.
		[w, Vector3(0.26, -0.6, 0.2), Vector3(-40, 0, -90)],
		[w + 0.15, Vector3(0.27, -0.62, 0.22), Vector3(-42, 0, -90)],
		# Coming back round to the front as the flip ends.
		[w + 0.45, Vector3(0.22, -0.4, -0.2), Vector3(0, 6, -50)],
		[w + 0.75, BASE_POS, BASE_ROT],
	]
	var finger_keys := [
		[0.0, RELAXED],
		[w, RELAXED_IN],
		[w + 0.15, RELAXED_IN],
		[w + 0.75, RELAXED],
	]
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		_add_hand_tracks(anim, side, s, 0.0 if side == "Right" else 0.015, hand_keys, finger_keys, [])

	_weight_track(anim, [[0.0, 0.0]])
	return anim


## Seconds of wind-up before a side flip's launch; must match PlayerController.SideflipWindupTime.
const SIDEFLIP_WINDUP := 0.25

## Side flip toward `lead` ("Right" or "Left"). During the wind-up the hands move apart at an angle:
## the leading hand, on the side of the flip, diagonally up and out, the other diagonally down and out.
## At the launch they sweep on the same way out of frame, stay there through the roll, and come back
## to the idle pose as the flip ends.
func _sideflip_animation(lead: String) -> Animation:
	var anim := Animation.new()
	anim.length = SIDEFLIP_WINDUP + 0.75
	var w := SIDEFLIP_WINDUP

	var lead_keys := [
		[0.0, BASE_POS, BASE_ROT],
		# Diagonally up and out, fingers tilted up.
		[w * 0.6, Vector3(0.34, -0.16, -0.34), Vector3(16, -10, -75)],
		[w, Vector3(0.44, -0.1, -0.3), Vector3(20, -20, -82)],
		# On up and out, out of frame.
		[w + 0.12, Vector3(0.64, 0.05, -0.05), Vector3(24, -40, -90)],
		[w + 0.5, Vector3(0.64, 0.06, -0.02), Vector3(24, -40, -90)],
		# Back in as the flip ends.
		[w + 0.65, Vector3(0.28, -0.15, -0.3), Vector3(20, 0, -40)],
		[w + 0.75, BASE_POS, BASE_ROT],
	]
	var trail_keys := [
		[0.0, BASE_POS, BASE_ROT],
		# Diagonally down and out, fingers tilted down.
		[w * 0.6, Vector3(0.33, -0.28, -0.32), Vector3(-4, -10, -70)],
		[w, Vector3(0.41, -0.33, -0.28), Vector3(-12, -20, -80)],
		# On down and out, out of frame.
		[w + 0.12, Vector3(0.62, -0.46, -0.05), Vector3(-20, -40, -90)],
		[w + 0.5, Vector3(0.62, -0.47, -0.02), Vector3(-20, -40, -90)],
		# Back in as the flip ends.
		[w + 0.65, Vector3(0.28, -0.38, -0.26), Vector3(5, 0, -40)],
		[w + 0.75, BASE_POS, BASE_ROT],
	]
	var finger_keys := [
		[0.0, RELAXED],
		[w, OPEN],
		[w + 0.5, OPEN],
		[w + 0.7, RELAXED],
		[w + 0.75, RELAXED],
	]
	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		var keys: Array = lead_keys if side == lead else trail_keys
		# The trailing hand follows the leading one slightly.
		_add_hand_tracks(anim, side, s, 0.0 if side == lead else 0.015, keys, finger_keys, [])

	_weight_track(anim, [[0.0, 0.0]])
	return anim


func _climb_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 1.0
	anim.loop_mode = Animation.LOOP_LINEAR
	var half := CLIMB_STRIDE * 0.5

	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		var plant_keys: Array
		var finger_keys: Array
		if side == "Right":
			plant_keys = _climb_reach(0.0, 0.0)
			finger_keys = _climb_fingers(0.0)
			plant_keys.append([1.0] + _grip(CLIMB_STRIDE))
			finger_keys.append([1.0, GRIP])
		else:
			plant_keys = [[0.0] + _grip(half), [0.47] + _grip(half)] + _climb_reach(0.5, half)
			finger_keys = [[0.0, GRIP], [0.47, GRIP]] + _climb_fingers(0.5)
			plant_keys.append([1.0] + _grip(half + CLIMB_STRIDE))
			finger_keys.append([1.0, GRIP])

		# Camera space: the same, seen from a camera climbing at one stride per cycle. While
		# PlantWeight is 1 these only show in the editor; in game the ladder frame takes over.
		var hand_keys := []
		for k in plant_keys:
			var rise: float = CLIMB_EYE + k[0] * CLIMB_STRIDE
			hand_keys.append([k[0], k[1] + Vector3(0, -rise, -CLIMB_RUNG_DISTANCE), k[2]])

		_add_hand_tracks(anim, side, s, 0.0, hand_keys, finger_keys, plant_keys)

	# The ladder frame jumps up a stride when the cycle wraps, so the hands' ladder keys must not
	# blend from the last key back to the first.
	for track in anim.get_track_count():
		if str(anim.track_get_path(track)).begins_with("PlantFrame"):
			anim.track_set_interpolation_loop_wrap(track, false)

	_weight_track(anim, [[0.0, 1.0]])
	return anim


## One crawling stride. The hands' world positions come from ViewmodelHands (PlantWeight is 1);
## this keys the fingers lifting off and flattening again, and a camera-space stand-in for the editor.
func _crawl_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 1.0
	anim.loop_mode = Animation.LOOP_LINEAR
	# Planted hands stay put while the camera moves on, so a hand lands lead ahead of its rest point
	# and lifts again lead behind it.
	var lead := CRAWL_STAND_IN_STRIDE * (1.0 - CRAWL_REACH) * 0.5
	var r := CRAWL_REACH

	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		var start := 0.0 if side == "Right" else 0.5
		var behind := CRAWL_STAND_IN + Vector3(0, 0, lead)
		var ahead := CRAWL_STAND_IN + Vector3(0, 0, -lead)
		var lifted := CRAWL_STAND_IN + Vector3(0, 0.06, 0)
		var tilted := CRAWL_ROT + Vector3(-20, 0, 0)
		var hand_keys: Array
		var finger_keys: Array
		if side == "Right":
			hand_keys = [[0.0, behind, CRAWL_ROT], [r * 0.5, lifted, tilted], [r, ahead, CRAWL_ROT], [1.0, behind, CRAWL_ROT]]
			finger_keys = [[0.0, FLAT], [r * 0.25, LIFTED], [r * 0.75, LIFTED], [r, FLAT], [1.0, FLAT]]
		else:
			# Half a cycle behind: planted, lifting at 0.5.
			var mid := CRAWL_STAND_IN + Vector3(0, 0, (start - r) * CRAWL_STAND_IN_STRIDE - lead)
			hand_keys = [[0.0, mid, CRAWL_ROT], [start, behind, CRAWL_ROT], [start + r * 0.5, lifted, tilted],
				[start + r, ahead, CRAWL_ROT], [1.0, mid, CRAWL_ROT]]
			finger_keys = [[0.0, FLAT], [start, FLAT], [start + r * 0.25, LIFTED], [start + r * 0.75, LIFTED],
				[start + r, FLAT], [1.0, FLAT]]
		_add_hand_tracks(anim, side, s, 0.0, hand_keys, finger_keys, [])

	_weight_track(anim, [[0.0, 1.0]])
	return anim


## One running cycle (two steps) in camera space. ViewmodelHands sets the time from the distance run.
func _run_animation() -> Animation:
	var anim := Animation.new()
	anim.length = 1.0
	anim.loop_mode = Animation.LOOP_LINEAR
	var count := RUN_KEYS.size()

	for side in ["Right", "Left"]:
		var s := 1.0 if side == "Right" else -1.0
		# The left hand is half a cycle behind: forward while the right one is back.
		var shift := 0 if side == "Right" else int(count * 0.5)
		var hand_keys := []
		var finger_keys := []
		for i in count + 1:
			var k: Array = RUN_KEYS[(i + shift) % count]
			var t := float(i) / count
			hand_keys.append([t, k[0], k[1]])
			finger_keys.append([t, k[2]])
		_add_hand_tracks(anim, side, s, 0.0, hand_keys, finger_keys, [])

	_weight_track(anim, [[0.0, 0.0]])
	return anim


## Keys [time, position, rotation] in the ladder frame for one hand letting go of the rung at
## height `rung` at time `start`, and reaching up to grip the one a stride above.
func _climb_reach(start: float, rung: float) -> Array:
	var above := rung + CLIMB_STRIDE
	return [
		[start] + _grip(rung),
		# Letting go: the hand comes off the rung, back toward the body.
		[start + CLIMB_REACH * 0.16] + _grip(rung, Vector3(0, 0.02, 0.05), Vector3(-15, 0, 0)),
		# Swinging up, clear of the rungs.
		[start + CLIMB_REACH * 0.52] + _grip(rung + CLIMB_STRIDE * 0.5, Vector3(0, -0.02, 0.12), Vector3(-25, 0, -10)),
		# Over the rung above, then down onto it.
		[start + CLIMB_REACH * 0.84] + _grip(above, Vector3(0, 0.04, 0.035), Vector3(-10, 0, 0)),
		[start + CLIMB_REACH] + _grip(above),
		[start + CLIMB_REACH * 1.12] + _grip(above),
	]


func _climb_fingers(start: float) -> Array:
	return [
		[start, GRIP],
		[start + CLIMB_REACH * 0.16, OPEN],
		[start + CLIMB_REACH * 0.8, OPEN],
		[start + CLIMB_REACH, GRIP],
		[start + CLIMB_REACH * 1.12, GRIP],
	]


## [position, rotation] of the right wrist gripping the rung at height `rung` in the ladder frame,
## shifted by `offset` and turned by `turn` (degrees).
func _grip(rung: float, offset := Vector3.ZERO, turn := Vector3.ZERO) -> Array:
	var rot := GRIP_ROT + turn
	var wrist := Vector3(GRIP_X, rung, 0) - Basis.from_euler(GRIP_ROT * (PI / 180.0)) * RUNG_IN_HAND
	return [wrist + offset, rot]
