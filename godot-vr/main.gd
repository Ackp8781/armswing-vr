extends Node3D
# Arm Swing VR: native OpenXR game for Quest.
# Press your hands on the ground or anything in the playground and push to move, jump and climb.
# Right thumbstick left/right snap-turns 30 degrees.

const VERSION_CODE := 16  # keep in step with version/code in export_presets.cfg
const UPDATE_URL := "https://ackp8781.github.io/armswing-vr/version.json"
const HEAD_RADIUS := 0.25    # size of the body ball in metres
const GRAVITY := 9.8          # m/s2
const FLING_BOOST := 1.6      # take-off speed compared with arm speed
const MAX_FLING := 7.0        # top speed in m/s
const GROUND_FRICTION := 6.0  # slows you on the ground
const RELEASE_DIST := 0.015   # how far a hand lifts off a surface before it lets go
const JUMP_MIN_SPEED := 0.9   # upward push in m/s that counts as a jump
const HISTORY_FRAMES := 8     # recent push speeds kept for the take-off
const Ape := preload("res://ape.gd")
const BUDDY_NECK := 0.70      # buddy neck height when it stands on its hands
const STEP_TIME := 0.17       # seconds a buddy hand is in the air
const HAND_RADIUS := 0.05     # a hand touches things this far from its centre
const GRAB_REACH := 0.012     # and grabs a wall that is this much further away
const SLIDE_FRICTION := 0.25  # slides and roofs are slippery
const FENCE := 60.0           # the fence stands this far from the middle on all four sides
const FENCE_TOP := 5.3
const EDGE := FENCE - 0.6     # your head can never get closer to the fence line than this, at any height
const MOON_DIR := Vector3(0.42, 0.50, -0.76)  # towards the moon; same as in playground_to_glb.py
const NIGHT := Color(0.06, 0.09, 0.135)
const FLICKER_LAMP := Vector3(-11.82, 5.75, -14.21)  # this lamp is not in the baked light

var update_label: Label3D
var update_url := ""
var a_was_down := false

var xr: XRInterface
var origin: XROrigin3D
var camera: XRCamera3D
var hands: Array[XRController3D] = []
var anchors := [null, null]
var normals: Array[Vector3] = [Vector3.UP, Vector3.UP]
var deepest: Array[float] = [0.0, 0.0]
var velocity := Vector3.ZERO
var history: Array[Vector3] = []
var last_arm := [null, null]
var space: PhysicsDirectSpaceState3D
var query := PhysicsShapeQueryParameters3D.new()
var ball := SphereShape3D.new()
var free_spots := [null, null]       # last place where each hand was clear of everything
var skins: Array[float] = [0.0, 0.0] # how far a planted hand's centre is from the surface
var last_head = null
var swings: Array[Node3D] = []
var spinner: Node3D
var balloons: Node3D
var flicker: Array[MeshInstance3D] = []
var eyes: Array[Node3D] = []
var snap_ready := true
var buddy: Ape
var buddy_pos := Vector3(0, 0, -4)
var buddy_yaw := 0.0
var buddy_speed := 0.0
var buddy_wave := 0.0
var steps := []  # for each buddy hand: where it is, where it steps from and to, and progress
var orbs: Array[MeshInstance3D] = []
# the player's own ape; ape.hands[i] belongs to hands[i]
var ape: Ape
var body_yaw := 0.0
var score := 0
var score_label: Label3D
var t := 0.0

func _ready() -> void:
	xr = XRServer.find_interface("OpenXR")
	if xr and xr.is_initialized():
		get_viewport().use_xr = true
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	else:
		push_warning("OpenXR not ready")
	_build_world()
	_build_player()
	buddy = Ape.new()
	add_child(buddy)
	for side in [1.0, -1.0]:
		var spot := buddy_pos + Vector3(side * 0.27, 0, 0.12)
		steps.append({"side": side, "at": spot, "from": spot, "to": spot, "k": 1.0})
	_check_for_update()

# Asks the website for the newest version. If newer, shows a notice;
# pressing A opens the APK download, which installs over this app and keeps it.
func _check_for_update() -> void:
	update_label = Label3D.new()
	update_label.position = Vector3(0, -0.35, -0.8)
	update_label.pixel_size = 0.001
	update_label.font_size = 36
	update_label.modulate = Color(1, 0.85, 0.2)
	update_label.no_depth_test = true
	camera.add_child(update_label)
	var req := HTTPRequest.new()
	add_child(req)
	req.request_completed.connect(func(result, code, _h, body):
		if result != HTTPRequest.RESULT_SUCCESS or code != 200:
			return
		var info = JSON.parse_string(body.get_string_from_utf8())
		if info is Dictionary and int(info.get("code", 0)) > VERSION_CODE:
			update_url = str(info.get("apk", ""))
			update_label.text = "Update %s available - press A to download" % info.get("name", ""))
	req.request(UPDATE_URL)

func _poll_update_button() -> void:
	if update_url == "":
		return
	for c in hands:
		if c.tracker == "right_hand":
			var down := c.is_button_pressed("ax_button")
			if down and not a_was_down:
				OS.shell_open(update_url)
			a_was_down = down

func _mat(c: Color, emit := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	if emit:
		m.emission_enabled = true
		m.emission = c
		m.emission_energy_multiplier = 2.0
	return m

func _mesh(mesh: Mesh, mat: Material, pos: Vector3, parent: Node) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	return mi

func _build_world() -> void:
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = NIGHT
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.66, 0.9)
	e.ambient_light_energy = 0.42
	e.fog_enabled = true
	e.fog_light_color = NIGHT
	e.fog_density = 0.022
	env.environment = e
	add_child(env)

	# The playground has its light baked in. These two only light the monkeys.
	var moonlight := DirectionalLight3D.new()
	moonlight.light_color = Color(0.62, 0.75, 1.0)
	moonlight.light_energy = 0.55
	add_child(moonlight)
	moonlight.look_at_from_position(MOON_DIR, Vector3.ZERO)
	var glow := DirectionalLight3D.new()
	glow.light_color = Color(1.0, 0.72, 0.45)
	glow.light_energy = 0.3
	add_child(glow)
	glow.look_at_from_position(Vector3(-0.5, 0.7, 0.8), Vector3.ZERO)

	query.shape = ball
	space = get_world_3d().direct_space_state
	_build_playground()
	var moon := _sprite("moon", Vector2(26, 26), Color(1, 1, 1), MOON_DIR.normalized() * 230.0, false)
	moon.material_override.disable_fog = true
	for p in LAMPS:
		_sprite("glow", Vector2(3.4, 3.4), Color(1, 0.72, 0.38, 0.26), p, true)
	flicker.append(_sprite("glow", Vector2(3.4, 3.4), Color(1, 0.72, 0.38, 0.26), FLICKER_LAMP, true))
	var pool := _sprite("glow", Vector2(11, 11), Color(0.5, 0.31, 0.14, 0.6), Vector3(FLICKER_LAMP.x, 0.03, FLICKER_LAMP.z), true)
	pool.material_override.billboard_mode = BaseMaterial3D.BILLBOARD_DISABLED
	pool.rotation.x = -PI / 2
	flicker.append(pool)
	# pairs of eyes between the trees outside the fence; they close when you come near
	for p in [Vector3(-65, 2.3, -12), Vector3(-16, 2.5, -66), Vector3(18, 2.1, -65), Vector3(66, 2.6, 5), Vector3(-66, 2.2, 30), Vector3(22, 2.4, 65), Vector3(65, 2.3, -40), Vector3(-30, 2.2, 66)]:
		var pair := Node3D.new()
		add_child(pair)
		pair.look_at_from_position(p, Vector3(0, p.y, 0))
		for side in [-0.16, 0.16]:
			var eye := _sprite("glow", Vector2(0.24, 0.2), Color(1, 0.9, 0.6), Vector3.ZERO, true)
			eye.material_override.disable_fog = true
			eye.reparent(pair, false)
			eye.position = Vector3(side, 0, 0)
		eyes.append(pair)

	var orb := SphereMesh.new(); orb.radius = 0.25; orb.height = 0.5
	var orb_m := _mat(Color(1, 0.8, 0.1), true)
	for op in ORBS:
		var om := _mesh(orb, orb_m, op, self)
		om.set_meta("base_y", op.y)
		orbs.append(om)

# Glowing bulbs of the lamps that never fail
const LAMPS := [Vector3(-4.8, 5.8, 2), Vector3(5.96, 5.8, -10.4), Vector3(25.8, 5.8, 3), Vector3(4, 5.8, 29.2), Vector3(-26.96, 5.8, 8.6),
	Vector3(17.41, 5.8, 27.13), Vector3(4.96, 5.8, 51.6), Vector3(-6.4, 5.8, -37.96), Vector3(35.04, 5.8, -38.4), Vector3(-41.6, 5.8, -42.04),
	Vector3(42.2, 5.8, 14), Vector3(-40.04, 5.8, -4.4), Vector3(-38.04, 5.8, 32.6), Vector3(34.04, 5.8, 37.4), Vector3(42.04, 5.8, -13.4)]
# Both fort towers, the HELP blocks, dome, monkey bars, doll, pipe, teddy, spinner and gate,
# then the net top, elephant, caterpillar, carousel roof, a playhouse, the highest stump and a hill
const ORBS := [Vector3(-4.5, 3.9, -22), Vector3(4.5, 6.3, -22), Vector3(-17.55, 8.7, -20), Vector3(17, 5.2, -5), Vector3(-10.5, 3.6, 10),
	Vector3(-23.5, 4.0, 16.2), Vector3(22.4, 1.5, -20), Vector3(-5, 4.8, 21), Vector3(10, 1.2, 8), Vector3(0, 1.2, 55.9),
	Vector3(0, 9.6, -46), Vector3(46, 3.8, -44), Vector3(47.75, 0.9, -0.1), Vector3(-46, 7.1, 2), Vector3(-46, 1.2, -47), Vector3(33.6, 2.8, 44.2), Vector3(47, 2.0, 42)]

func _sprite(picture: String, size: Vector2, color: Color, pos: Vector3, add: bool) -> MeshInstance3D:
	var quad := QuadMesh.new(); quad.size = size
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_texture = load("res://models/map/%s.png" % picture)
	m.albedo_color = color
	m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	if add:
		m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	return _mesh(quad, m, pos, self)

# The model comes from Claude 3D Builds. Its corners carry the baked light.
func _build_playground() -> void:
	var model: Node3D = load("res://models/playground.glb").instantiate()
	add_child(model)
	var looks := {}
	var moving := {}
	for n in model.find_children("*", "MeshInstance3D", true, false):
		var words: PackedStringArray = n.name.split("_")
		if words[0] == "Collide":
			var shape := ConcavePolygonShape3D.new()
			shape.set_faces(n.mesh.get_faces())
			_add_solid(shape, Vector3.ZERO)
			n.queue_free()
			continue
		var look := words[1]
		if words.size() > 2 and words[2] == "face":
			look = "face_" + words[1]
		if not looks.has(look):
			looks[look] = _map_material(look)
		n.material_override = looks[look]
		if words[0] == "Map":
			continue
		# all meshes of one moving piece share a pivot
		if not moving.has(words[0]):
			var pivot := Node3D.new()
			add_child(pivot)
			pivot.position = n.position
			moving[words[0]] = pivot
			if words[0].begins_with("Swing"): swings.append(pivot)
			elif words[0] == "Spinner": spinner = pivot
			else: balloons = pivot
		n.reparent(moving[words[0]], false)
		n.position = Vector3.ZERO
	for side in [-1.0, 1.0]:
		for along in [true, false]:
			var fence := BoxShape3D.new()
			# thick, and all of the thickness is on the outside
			var out: float = side * (FENCE + 0.95)
			fence.size = Vector3(2 * FENCE + 4, FENCE_TOP, 2) if along else Vector3(2, FENCE_TOP, 2 * FENCE + 4)
			_add_solid(fence, Vector3(0, FENCE_TOP / 2, out) if along else Vector3(out, FENCE_TOP / 2, 0))

func _add_solid(shape: Shape3D, pos: Vector3) -> void:
	var body := StaticBody3D.new()
	var c := CollisionShape3D.new()
	c.shape = shape
	body.add_child(c)
	add_child(body)
	body.position = pos

func _map_material(look: String) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.vertex_color_use_as_albedo = true
	m.vertex_color_is_srgb = true
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	if look == "grass":
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
	elif look != "glow":
		m.albedo_texture = load("res://models/map/%s.png" % ("ground" if look in ["sand", "hill"] else look))
	return m

# Swings creak on their own, the merry-go-round turns slowly and one lamp is dying.
func _update_playground(dt: float) -> void:
	for i in swings.size():
		var push := 0.09 + 0.16 * (0.5 + 0.5 * sin(t * 0.11 + i * 1.9))
		swings[i].rotation.z = sin(t * 1.55 + i * 0.8) * push * (0.3 if i == 3 else 1.0)
	spinner.rotation.y += dt * (0.22 + 0.16 * sin(t * 0.17))
	balloons.rotation = Vector3(sin(t * 0.6) * 0.07, 0, cos(t * 0.47) * 0.09)
	# mostly on, with short dark gaps
	var on := 0.0 if fmod(t, 7.3) < 0.9 and sin(t * 41.0) + sin(t * 23.0) > -0.3 else 1.0
	for f in flicker:
		f.visible = on > 0.5
	for i in eyes.size():
		var near := eyes[i].global_position.distance_to(camera.global_position) < 17.0
		var blink := fmod(t + i * 1.7, 5.5 + i * 0.6) < 0.16
		eyes[i].scale.y = move_toward(eyes[i].scale.y, 0.02 if near or blink else 1.0, dt * 9.0)

func _build_player() -> void:
	origin = XROrigin3D.new()
	add_child(origin)
	camera = XRCamera3D.new()
	camera.position.y = 1.6
	origin.add_child(camera)
	score_label = Label3D.new()
	score_label.text = "Orbs: 0/%d" % ORBS.size()
	score_label.position = Vector3(0, -0.25, -0.8)
	score_label.pixel_size = 0.001
	score_label.font_size = 48
	score_label.no_depth_test = true
	camera.add_child(score_label)
	ape = Ape.new()
	add_child(ape)
	ape.hide_head()
	for tracker in ["left_hand", "right_hand"]:
		var c := XRController3D.new()
		c.tracker = tracker
		origin.add_child(c)
		hands.append(c)

# Runs every rendered frame, in step with the headset tracking.
func _process(dt: float) -> void:
	t += dt
	_turn_input()
	var local_hands := _read_hands()
	_locomotion(minf(dt, 0.05), local_hands)
	_update_avatar(dt, local_hands)
	_poll_update_button()
	_update_buddy(dt)
	_update_orbs()
	_update_playground(dt)

# ---------- hand-push locomotion ----------
# Your body has no legs. Press a hand onto the ground or any equipment and push:
# the planted hand stays put in the world, so the body moves the other way.
# Let go mid-push and you keep the momentum, so you can run, jump and climb.

# Moves a ball from one point to another. Returns null when the way is clear, or else
# where its centre stops ("at") and which way the surface faces ("n").
func _sweep(from: Vector3, to: Vector3, radius: float) -> Variant:
	ball.radius = radius
	query.transform = Transform3D(Basis(), from)
	query.motion = to - from
	var part := space.cast_motion(query)
	if part.is_empty() or part[1] >= 1.0:
		return null
	var stop := from + query.motion * part[0]
	query.transform.origin = from + query.motion * part[1]
	query.motion = Vector3.ZERO
	var touch := space.get_rest_info(query)
	var n: Vector3 = touch.normal if touch else (from - to).normalized()
	return {"at": stop, "n": n}

# What a hand meets on its way from the last clear spot: a surface of the playground or the ground.
func _touch(i: int, hand: Vector3) -> Variant:
	if free_spots[i] == null:
		free_spots[i] = camera.global_position
	# Nothing beyond the fence can be held, so nobody can pull themselves over the top.
	if hand.y > FENCE_TOP - 0.15 and maxf(absf(hand.x), absf(hand.z)) > FENCE - 0.15:
		return null
	var hit: Variant = _sweep(free_spots[i], hand, HAND_RADIUS)
	if hit != null and hit.at.y > 0.0:
		hit.skin = HAND_RADIUS
		return hit
	if hand.y < 0.0:
		return {"at": Vector3(hand.x, 0, hand.z), "n": Vector3.UP, "skin": 0.0}
	free_spots[i] = hand
	ball.radius = HAND_RADIUS + GRAB_REACH
	query.transform = Transform3D(Basis(), hand)
	query.motion = Vector3.ZERO
	var near := space.get_rest_info(query)
	if near:
		return {"at": hand, "n": near.normal, "skin": HAND_RADIUS}
	return null

# Puts the player somewhere else at once.
func teleport(p: Vector3) -> void:
	origin.global_position = p
	velocity = Vector3.ZERO
	history.clear()
	anchors = [null, null]
	last_arm = [null, null]
	free_spots = [null, null]
	last_head = null

# Hand positions in the player's own space, or null while a controller is not tracked.
func _read_hands() -> Array:
	var out := []
	for c in hands:
		out.append(c.position if c.get_has_tracking_data() else null)
	return out

func _locomotion(dt: float, local_hands: Array) -> void:
	if dt <= 0.0:
		return
	var shift := Vector3.ZERO
	var arm_push := Vector3.ZERO
	var planted_count := 0
	var launch := false
	# In the air: fall first, so a take-off moves the body before hands are checked.
	if anchors[0] == null and anchors[1] == null:
		velocity.y -= GRAVITY * dt
		origin.global_position += velocity * dt
	for i in local_hands.size():
		if local_hands[i] == null:
			anchors[i] = null
			last_arm[i] = null
			free_spots[i] = null
			continue
		var hand_world: Vector3 = origin.global_transform * local_hands[i]
		var arm: Vector3 = origin.global_basis * local_hands[i]
		# Speed of the arm itself. Body speed is left out, so a landing is not a push.
		var arm_speed := Vector3.ZERO
		if last_arm[i] != null:
			arm_speed = (arm - last_arm[i]) / dt
		last_arm[i] = arm
		if anchors[i] == null:
			var hit: Variant = _touch(i, hand_world)
			# A hand that is already leaving the surface must not grab it again.
			if hit != null and (arm_speed + velocity).dot(hit.n) <= 0.05:
				anchors[i] = hit.at
				normals[i] = hit.n
				skins[i] = hit.skin
				deepest[i] = arm.dot(hit.n)
				free_spots[i] = hit.at + hit.n * 0.01
		if anchors[i] == null:
			continue
		var depth := arm.dot(normals[i])
		deepest[i] = minf(deepest[i], depth)
		if depth - deepest[i] > RELEASE_DIST:
			anchors[i] = null
			launch = true
			continue
		var push: Vector3 = anchors[i] - hand_world
		# A hand can push you off a surface but never pull you back onto it.
		var along := push.dot(normals[i])
		if along < 0.0:
			push -= normals[i] * along
		shift += push
		arm_push -= arm_speed
		planted_count += 1
	if planted_count > 0:
		shift /= planted_count
		origin.global_position += shift
		history.append(arm_push / planted_count)
		if history.size() > HISTORY_FRAMES:
			history.pop_front()
		velocity = Vector3.ZERO
		# The push is ending: arms slow down while the body still has speed. Take off now,
		# with the speed from the strong part of the push.
		var best := _best_push()
		var now := (history[-1] as Vector3).dot(best.normalized())
		if best.y > JUMP_MIN_SPEED and now < best.length() * 0.5:
			_take_off(best)
			for i in anchors.size():
				anchors[i] = null
	else:
		if launch:
			_take_off(_best_push())
		history.clear()
	_body_collide(dt)

# Average of the fastest half of the recent pushes, so one late slow frame cannot kill a jump.
func _best_push() -> Vector3:
	if history.is_empty():
		return Vector3.ZERO
	var sorted := history.duplicate()
	sorted.sort_custom(func(a, b): return a.length() > b.length())
	var count := maxi(1, sorted.size() / 2)
	var sum := Vector3.ZERO
	for i in count:
		sum += sorted[i]
	return sum / count

func _take_off(push: Vector3) -> void:
	velocity = (push * FLING_BOOST).limit_length(MAX_FLING)
	history.clear()

func _turn_input() -> void:
	var stick_x := 0.0
	for c in hands:
		if c.tracker == "right_hand":
			stick_x = c.get_vector2("primary").x
	if abs(stick_x) > 0.7 and snap_ready:
		_snap_turn(-sign(stick_x) * PI / 6)
		snap_ready = false
	if abs(stick_x) < 0.3:
		snap_ready = true

# The body is only a head, like a ball with arms. Gravity pulls it down until a
# hand or the head touches something, so you rest on your hands, not your legs.
func _body_collide(dt: float) -> void:
	var start := camera.global_position
	var head := start
	# never pass through a wall, however fast
	if last_head != null and last_head.distance_to(head) < 3.0:
		var hit: Variant = _sweep(last_head, head, HEAD_RADIUS * 0.6)
		if hit != null:
			head = hit.at
	var up := 0.0
	var touched := false
	for k in 4:
		var n := Vector3.ZERO
		var depth := HEAD_RADIUS - head.y
		if depth > 0.0:
			n = Vector3.UP
		else:
			ball.radius = HEAD_RADIUS
			query.transform = Transform3D(Basis(), head)
			query.motion = Vector3.ZERO
			var touch := space.get_rest_info(query)
			if touch.is_empty():
				break
			n = touch.normal
			depth = HEAD_RADIUS - (head - touch.point).dot(n)
			if depth <= 0.0005:
				break
		head += n * depth
		touched = true
		up = maxf(up, n.y)
		var into := velocity.dot(n)
		if into < 0:
			velocity -= n * into
	# The barrier goes on above the fence: it stops you and takes away your outward speed.
	for axis in [0, 2]:
		if absf(head[axis]) > EDGE:
			head[axis] = signf(head[axis]) * EDGE
			if velocity[axis] * head[axis] > 0.0:
				velocity[axis] = 0.0
	origin.global_position += head - start
	last_head = head
	if touched:
		# slopes are slides; flat floors stop you
		var grip := SLIDE_FRICTION if up > 0.3 and up < 0.97 else GROUND_FRICTION
		var f: float = 1.0 - min(1.0, grip * dt)
		velocity.x *= f
		velocity.z *= f

func _snap_turn(angle: float) -> void:
	# rotate around the head, not the origin, so the player does not slide
	var head := camera.global_position
	var t3 := origin.global_transform
	t3.origin -= head
	t3 = t3.rotated(Vector3.UP, angle)
	t3.origin += head
	origin.global_transform = t3
	# the turn moves the hands too; do not read that as an arm push
	last_arm = [null, null]
	anchors = [null, null]
	free_spots = [null, null]
	history.clear()
	body_yaw += angle

# ---------- the player's own ape ----------

# Height of the ground or whatever is under a point.
func _floor_under(p: Vector3) -> float:
	var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(p, Vector3(p.x, 0, p.z)))
	return hit.position.y if hit else 0.0

func _update_avatar(dt: float, local_hands: Array) -> void:
	# The body follows the way you look, even when you look straight down.
	var look := -camera.global_basis.z
	var flat := Vector3(look.x, 0, look.z)
	if flat.length() < 0.35:
		flat = camera.global_basis.y * (1.0 if look.y < 0.0 else -1.0)
		flat.y = 0
	body_yaw = lerp_angle(body_yaw, atan2(-flat.x, -flat.z), minf(1.0, dt * 8.0))
	var facing := Basis(Vector3.UP, body_yaw)
	var neck := camera.global_position + facing * Vector3(0, -0.22, 0.05)
	# Near the ground the body leans, so it trails behind the hands.
	var room := (neck.y - _floor_under(neck)) / Ape.BODY_LENGTH
	var lean := maxf(0.1, acos(clampf(room, 0.17, 1.0)))
	# The model faces +Z and the player looks along -Z, so turn it half way round.
	ape.pose_body(Transform3D(facing * Basis(Vector3.RIGHT, -lean) * Basis(Vector3.UP, PI), neck))
	for i in hands.size():
		if local_hands[i] == null:
			ape.hang_arm(i)
			continue
		# A planted hand rests on the surface; a free hand follows the controller.
		var hand: Vector3 = origin.global_transform * local_hands[i]
		if anchors[i] != null:
			hand = anchors[i] + normals[i] * (Ape.PALM_HEIGHT - skins[i])
		ape.pose_arm(i, Transform3D(hands[i].global_basis.orthonormalized(), hand))

# ---------- buddy ----------
# It walks on its hands: one hand stays planted while the other swings to the next spot.
func _update_buddy(dt: float) -> void:
	var head := camera.global_position
	var to_p := head - buddy_pos
	to_p.y = 0
	var dist := to_p.length()
	if dist > 0.01:
		buddy_yaw = lerp_angle(buddy_yaw, atan2(to_p.x, to_p.z), minf(1.0, dt * 4.0))
	var facing := Basis(Vector3.UP, buddy_yaw)
	var goal := 0.0
	if dist > 2.2:
		goal = clampf((dist - 2.0) * 1.2, 0.5, 3.0)
	buddy_speed = move_toward(buddy_speed, goal, dt * 4.0)
	# walk round things: take the first clear direction, nearest to the straight one
	var clear := false
	for turn_by in [0.0, 0.5, -0.5, 1.0, -1.0, 1.5, -1.5]:
		var way := facing.z.rotated(Vector3.UP, turn_by)
		var chest := buddy_pos + Vector3(0, 0.6, 0)
		if _sweep(chest, chest + way * 0.9, 0.3) == null:
			buddy_pos += way * buddy_speed * dt
			buddy_pos = buddy_pos.clamp(Vector3(-EDGE, 0, -EDGE), Vector3(EDGE, 0, EDGE))
			clear = true
			break
	if not clear:
		buddy_speed = 0.0

	# standing still, it lifts its right hand to you now and then
	var greet := buddy_speed < 0.05 and fmod(t, 9.0) < 3.0
	buddy_wave = move_toward(buddy_wave, 1.0 if greet else 0.0, dt * 2.0)
	var lift := smoothstep(0.0, 1.0, buddy_wave)

	var high := 0.0
	for i in 2:
		var st: Dictionary = steps[i]
		var other: Dictionary = steps[1 - i]
		var rest: Vector3 = buddy_pos + facing * Vector3(st.side * 0.27, 0, 0.14)
		if st.k >= 1.0:
			var off: float = st.at.distance_to(rest)
			if off > 0.16 and other.k >= 0.75 and off >= other.at.distance_to(buddy_pos + facing * Vector3(other.side * 0.27, 0, 0.14)) - 0.01:
				st.from = st.at
				st.k = 0.0
		if st.k < 1.0:
			st.k = minf(1.0, st.k + dt / STEP_TIME)
			# land ahead of the resting spot, so the body passes over the hand
			st.to = rest + facing.z * minf(buddy_speed * 0.12, 0.3)
			st.at = st.from.lerp(st.to, smoothstep(0.0, 1.0, st.k))
			st.at.y = sin(st.k * PI) * 0.12
			high = maxf(high, sin(st.k * PI))

	var breath := sin(t * 1.7) * 0.006
	var lean := 0.42 + minf(buddy_speed, 3.0) * 0.12
	var sway: float = (steps[0].at.y - steps[1].at.y) * 0.5 + lift * 0.10
	var neck := buddy_pos + facing * Vector3(sway * 0.5, BUDDY_NECK + breath + high * 0.02 * minf(buddy_speed, 1.0), 0.10)
	buddy.pose_body(Transform3D(facing * Basis(Vector3.RIGHT, lean) * Basis(Vector3.BACK, -sway * 0.8), neck))

	# look at the player, with small slow glances
	var eye := neck + Vector3(0, 0.15, 0)
	var pitch := clampf(atan2(eye.y - head.y, maxf(dist, 0.5)), -0.6, 0.5)
	var turn := clampf(wrapf(atan2(to_p.x, to_p.z) - buddy_yaw, -PI, PI), -0.9, 0.9)
	var glance := sin(t * 0.7) * sin(t * 0.31) * 0.25
	buddy.head.global_transform = Transform3D(facing * Basis(Vector3.UP, turn + glance) * Basis(Vector3.RIGHT, pitch) * Basis(Vector3.BACK, sin(t * 0.43) * 0.06), neck)

	for i in 2:
		var spot: Vector3 = steps[i].at + Vector3(0, Ape.PALM_HEIGHT, 0)
		# fingers point forward, a little outward
		var grip := facing * Basis(Vector3.UP, PI + steps[i].side * 0.2)
		if steps[i].k < 1.0:
			grip = grip * Basis(Vector3.RIGHT, -sin(steps[i].k * PI) * 0.6)
		if i == 1 and lift > 0.0:
			var raised := neck + facing * Vector3(-0.38 + sin(t * 5.0) * 0.05, 0.06, 0.30)
			spot = spot.lerp(raised, lift)
			var open := facing * Basis(Vector3.BACK, -sin(t * 5.0) * 0.2) * Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, 1.25)
			grip = Basis(grip.get_rotation_quaternion().slerp(open.get_rotation_quaternion(), lift))
		buddy.pose_arm(i, Transform3D(grip, spot))

func _update_orbs() -> void:
	var head := camera.global_position
	for o in orbs:
		if not o.visible:
			continue
		o.position.y = o.get_meta("base_y") + sin(t * 2.0 + o.position.x) * 0.15
		var near := o.global_position.distance_to(head) < 0.7
		for c in hands:
			if c.global_position.distance_to(o.global_position) < 0.35:
				near = true
		if near:
			o.visible = false
			score += 1
			score_label.text = "Orbs: %d/%d" % [score, ORBS.size()]
