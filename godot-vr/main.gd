extends Node3D
# Arm Swing VR: native OpenXR game for Quest.
# Press your hands on the ground, boxes or trees and push to move, jump and climb.
# Right thumbstick left/right snap-turns 30 degrees.

const VERSION_CODE := 10  # keep in step with version/code in export_presets.cfg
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
var solids: Array[AABB] = []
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
	e.background_color = Color(0.53, 0.72, 0.91)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.7, 0.75, 0.8)
	e.ambient_light_energy = 0.6
	e.fog_enabled = true
	e.fog_light_color = Color(0.53, 0.72, 0.91)
	e.fog_density = 0.02
	env.environment = e
	add_child(env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 30, 0)
	sun.light_energy = 1.1
	add_child(sun)

	var ground := PlaneMesh.new()
	ground.size = Vector2(200, 200)
	_mesh(ground, _mat(Color(0.36, 0.6, 0.29)), Vector3.ZERO, self)

	var trunk_m := _mat(Color(0.48, 0.32, 0.19))
	var leaf_m := _mat(Color(0.18, 0.49, 0.2))
	var trunk := CylinderMesh.new(); trunk.top_radius = 0.15; trunk.bottom_radius = 0.2; trunk.height = 1.5
	var leaf := CylinderMesh.new(); leaf.top_radius = 0.0; leaf.bottom_radius = 1.0; leaf.height = 2.5
	var rng := RandomNumberGenerator.new(); rng.seed = 7
	for i in 80:
		var a := rng.randf() * TAU
		var r := 6.0 + rng.randf() * 50.0
		var p := Vector3(cos(a) * r, 0, sin(a) * r)
		_mesh(trunk, trunk_m, p + Vector3(0, 0.75, 0), self)
		solids.append(AABB(p + Vector3(-0.2, 0, -0.2), Vector3(0.4, 1.5, 0.4)))
		solids.append(AABB(p + Vector3(-0.7, 1.4, -0.7), Vector3(1.4, 1.6, 1.4)))
		_mesh(leaf, leaf_m, p + Vector3(0, 2.5, 0), self)

	var orb := SphereMesh.new(); orb.radius = 0.25; orb.height = 0.5
	var orb_m := _mat(Color(1, 0.8, 0.1), true)
	_build_course(rng)
	for i in 10:
		var a := rng.randf() * TAU
		var r := 5.0 + rng.randf() * 30.0
		var op := Vector3(cos(a) * r, 0.5, sin(a) * r)
		if i < solids.size() and i % 2 == 0:
			var top: AABB = solids[solids.size() - 1 - i]
			op = top.get_center(); op.y = top.end.y + 0.6
		var om := _mesh(orb, orb_m, op, self)
		om.set_meta("base_y", op.y)
		orbs.append(om)

# Boxes, steps and towers to climb; each one is solid for the hands and body.
func _build_course(rng: RandomNumberGenerator) -> void:
	var wood := _mat(Color(0.62, 0.45, 0.3))
	var stone := _mat(Color(0.55, 0.57, 0.6))
	var layout := [
		[Vector3(2, 0, -3), Vector3(1.5, 0.6, 1.5)], [Vector3(3.5, 0, -4.5), Vector3(1.5, 1.2, 1.5)],
		[Vector3(5, 0, -6), Vector3(1.5, 1.8, 1.5)], [Vector3(6.5, 0, -7.5), Vector3(1.5, 2.4, 1.5)],
		[Vector3(-4, 0, -2), Vector3(4, 1.0, 0.4)], [Vector3(-6, 0, 3), Vector3(2.5, 3.0, 2.5)],
		[Vector3(0, 0, 6), Vector3(6, 0.5, 3)], [Vector3(0, 0.5, 7), Vector3(3, 0.6, 1.5)]]
	for i in 14:
		var a := rng.randf() * TAU
		var r := 8.0 + rng.randf() * 20.0
		var h := 0.5 + rng.randf() * 2.5
		layout.append([Vector3(cos(a) * r, 0, sin(a) * r), Vector3(1.2 + rng.randf(), h, 1.2 + rng.randf())])
	for item in layout:
		var pos: Vector3 = item[0]
		var size: Vector3 = item[1]
		var bm := BoxMesh.new(); bm.size = size
		_mesh(bm, wood if size.y < 1.5 else stone, pos + Vector3(0, size.y / 2, 0), self)
		solids.append(AABB(pos - Vector3(size.x / 2, 0, size.z / 2), size))

func _build_player() -> void:
	origin = XROrigin3D.new()
	add_child(origin)
	camera = XRCamera3D.new()
	camera.position.y = 1.6
	origin.add_child(camera)
	score_label = Label3D.new()
	score_label.text = "Orbs: 0/10"
	score_label.position = Vector3(0, -0.25, -0.8)
	score_label.pixel_size = 0.001
	score_label.font_size = 48
	score_label.no_depth_test = true
	camera.add_child(score_label)
	ape = Ape.new()
	add_child(ape)
	ape.head.visible = false  # it would block your view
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

# ---------- hand-push locomotion ----------
# Your body has no legs. Press a hand onto the ground, a box or a tree and push:
# the planted hand stays put in the world, so the body moves the other way.
# Let go mid-push and you keep the momentum, so you can run, jump and climb.

func _is_solid(p: Vector3) -> bool:
	if p.y < 0.0:
		return true
	for b in solids:
		if b.has_point(p):
			return true
	return false

# Point on the nearest surface face, so a planted hand starts on the surface.
func _surface_point(p: Vector3) -> Vector3:
	if p.y < 0.0:
		var best := Vector3(p.x, 0.0, p.z)
		for b in solids:
			if b.has_point(p):
				return _push_out(b, p)
		return best
	for b in solids:
		if b.has_point(p):
			return _push_out(b, p)
	return p

func _push_out(b: AABB, p: Vector3) -> Vector3:
	var lo := p - b.position
	var hi := b.end - p
	var out := p
	var m: float = min(lo.x, hi.x, lo.y, hi.y, lo.z, hi.z)
	if m == lo.x: out.x = b.position.x
	elif m == hi.x: out.x = b.end.x
	elif m == lo.y: out.y = b.position.y
	elif m == hi.y: out.y = b.end.y
	elif m == lo.z: out.z = b.position.z
	else: out.z = b.end.z
	return out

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
			continue
		var hand_world: Vector3 = origin.global_transform * local_hands[i]
		var arm: Vector3 = origin.global_basis * local_hands[i]
		# Speed of the arm itself. Body speed is left out, so a landing is not a push.
		var arm_speed := Vector3.ZERO
		if last_arm[i] != null:
			arm_speed = (arm - last_arm[i]) / dt
		last_arm[i] = arm
		if anchors[i] == null and _is_solid(hand_world):
			var spot := _surface_point(hand_world)
			var n := spot - hand_world
			n = n.normalized() if n.length() > 0.001 else Vector3.UP
			# A hand that is already leaving the surface must not grab it again.
			if (arm_speed + velocity).dot(n) <= 0.05:
				anchors[i] = spot
				normals[i] = n
				deepest[i] = arm.dot(n)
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
	var head := camera.global_position
	var fix := Vector3.ZERO
	if head.y < HEAD_RADIUS:
		fix.y = HEAD_RADIUS - head.y
	for bx in solids:
		var q: Vector3 = head.clamp(bx.position, bx.end)
		var d := head - q
		var dist := d.length()
		if dist < HEAD_RADIUS:
			if dist < 0.0001:
				d = _push_out(bx.grow(HEAD_RADIUS), head) - head
				fix += d
			else:
				fix += d / dist * (HEAD_RADIUS - dist)
	if fix != Vector3.ZERO:
		origin.global_position += fix
		var n := fix.normalized()
		var into := velocity.dot(n)
		if into < 0:
			velocity -= n * into
		var f: float = 1.0 - min(1.0, GROUND_FRICTION * dt)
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
	history.clear()
	body_yaw += angle

# ---------- the player's own ape ----------

# Height of the ground or box top under a point.
func _floor_under(p: Vector3) -> float:
	var y := 0.0
	for b in solids:
		if p.x > b.position.x and p.x < b.end.x and p.z > b.position.z and p.z < b.end.z and b.end.y <= p.y:
			y = maxf(y, b.end.y)
	return y

func _update_avatar(dt: float, local_hands: Array) -> void:
	# The body follows the way you look, even when you look straight down.
	var look := -camera.global_basis.z
	var flat := Vector3(look.x, 0, look.z)
	if flat.length() < 0.35:
		flat = camera.global_basis.y * (1.0 if look.y < 0.0 else -1.0)
		flat.y = 0
	body_yaw = lerp_angle(body_yaw, atan2(-flat.x, -flat.z), minf(1.0, dt * 8.0))
	var facing := Basis(Vector3.UP, body_yaw)
	var neck := camera.global_position + facing * Vector3(0, -0.17, 0.13)
	# Near the ground the body leans, so it trails behind the hands.
	var room := (neck.y - _floor_under(neck)) / Ape.BODY_LENGTH
	var lean := maxf(0.3, acos(clampf(room, 0.17, 1.0)))
	# The model faces +Z and the player looks along -Z, so turn it half way round.
	ape.pose_body(Transform3D(facing * Basis(Vector3.RIGHT, -lean) * Basis(Vector3.UP, PI), neck))
	for i in hands.size():
		ape.show_arm(i, local_hands[i] != null)
		if local_hands[i] == null:
			continue
		# A planted hand rests on the surface; a free hand follows the controller.
		var hand: Vector3 = origin.global_transform * local_hands[i]
		if anchors[i] != null:
			hand = anchors[i] + normals[i] * Ape.PALM_HEIGHT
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
	buddy_pos += facing.z * buddy_speed * dt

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
			score_label.text = "Orbs: %d/10" % score
