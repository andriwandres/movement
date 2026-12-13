# Loads and instantiates every scene under res://Scenes, so CI catches broken resource paths, missing
# scripts and scenes that no longer parse. Godot only logs most of these problems and carries on, so
# any error the engine logs while a scene loads also counts as a failure. Exits with code 1 if any
# scene fails.
#
# Run from the project folder after building the C# project and importing the assets:
#   godot --headless --import
#   godot --headless --script res://Tools/check_scenes.gd
extends SceneTree

const SCENES_DIR := "res://Scenes"


## Counts the errors the engine logs, such as a scene pointing at a file that no longer exists.
class ErrorCounter extends Logger:
	var count := 0

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String,
			_editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		if error_type != ERROR_TYPE_WARNING:
			count += 1


func _init() -> void:
	var paths := _find_scenes(SCENES_DIR)
	if paths.is_empty():
		printerr("No scenes found under %s" % SCENES_DIR)
		quit(1)
		return

	var errors := ErrorCounter.new()
	OS.add_logger(errors)
	var failed := 0
	for path in paths:
		var errors_before := errors.count
		var scene := ResourceLoader.load(path, "PackedScene", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
		if scene == null:
			printerr("FAIL  %s: could not be loaded" % path)
			failed += 1
			continue
		var node := scene.instantiate()
		if node == null:
			printerr("FAIL  %s: could not be instantiated" % path)
			failed += 1
			continue
		node.free()
		if errors.count > errors_before:
			printerr("FAIL  %s: logged %d error(s), see above" % [path, errors.count - errors_before])
			failed += 1
			continue
		print("ok    %s" % path)
	OS.remove_logger(errors)

	print("%d of %d scenes loaded" % [paths.size() - failed, paths.size()])
	quit(1 if failed > 0 else 0)


func _find_scenes(dir_path: String) -> PackedStringArray:
	var found := PackedStringArray()
	for file in DirAccess.get_files_at(dir_path):
		if file.ends_with(".tscn") or file.ends_with(".scn"):
			found.append(dir_path.path_join(file))
	for sub in DirAccess.get_directories_at(dir_path):
		found.append_array(_find_scenes(dir_path.path_join(sub)))
	return found
