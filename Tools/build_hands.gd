# Builds the first-person hands asset, res://Scenes/Hands.tscn (docs/hands.md):
# both hands and forearms from primitive meshes, jointed fingers, and the idle and vault animations.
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
