extends SceneTree
# Renders the README art in the game's own UI style (Ui.cs tokens, Mochiy Pop font), at 4x the in-game size:
#   docs/readme/logo-v2.png         the title-screen logo, with a white sticker edge for GitHub's dark theme
#   docs/readme/h-*.png          section headings as tilted sticker tabs (like StickerTab)
#   docs/readme/btn-*.png        link buttons as stickers (like the menu buttons)
#   docs/screenshots/<name>.png  every raw shot in <raw dir>, framed like an in-game panel
# Usage: godot-mono --path . --script tools/render_readme_art.gd -- <raw screenshot dir>
# Take the raw shots with the game's --shot flag (see docs/DEVELOPMENT.md).

const INK = Color("#4a3a5c")
const BUBBLEGUM = Color("#ff9ec7")
const BUTTER = Color("#ffe98a")
const MINT = Color("#a8ebc4")
const SKY = Color("#a9d6ff")
const S = 4 # scale over the in-game 480x270 UI

var font: Font

func _init():
	font = load("res://assets/fonts/MochiyPopOne-Latin.ttf")
	var raw = OS.get_cmdline_user_args()[0] if OS.get_cmdline_user_args().size() > 0 else ""
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://docs/readme"))
	await save(logo(), "res://docs/readme/logo-v2.png")
	for h in [["friends", "Better with friends", BUBBLEGUM], ["life", "A little life in Puffwell", MINT],
			["seasons", "Four seasons", SKY], ["install", "Install", BUTTER], ["yours", "Make it yours", MINT], ["more", "More", BUBBLEGUM]]:
		await save(tab(h[1], h[2]), "res://docs/readme/h-%s.png" % h[0])
	await save(button("Download for Windows", BUTTER, 16), "res://docs/readme/btn-download.png")
	await save(button("How to play", BUBBLEGUM, 11), "res://docs/readme/btn-howto.png")
	await save(button("Build from source", BUBBLEGUM, 11), "res://docs/readme/btn-source.png")
	if raw != "":
		for f in DirAccess.get_files_at(raw):
			if f.ends_with(".png"):
				await save(framed(raw.path_join(f)), "res://docs/screenshots/" + f)
	quit()

# Ui.Sticker: ink border, thicker bottom edge, round corners
func sticker(bg: Color, radius: int, bottom: int, pad_x: int, pad_y: int) -> StyleBoxFlat:
	var s = StyleBoxFlat.new()
	s.bg_color = bg
	s.border_color = INK
	s.anti_aliasing = true
	s.set_border_width_all(2 * S)
	s.border_width_bottom = bottom * S
	s.set_corner_radius_all(radius * S)
	s.content_margin_left = pad_x * S
	s.content_margin_right = pad_x * S
	s.content_margin_top = pad_y * S
	s.content_margin_bottom = pad_y * S
	return s

func label(text: String, size: int, box: StyleBoxFlat) -> Label:
	var l = Label.new()
	l.text = text
	l.add_theme_font_override("font", font)
	l.add_theme_font_size_override("font_size", size * S)
	l.add_theme_color_override("font_color", INK)
	l.add_theme_stylebox_override("normal", box)
	return l

func tab(text: String, color: Color) -> Control:
	var l = label(text, 16, sticker(color, 7, 3, 9, 2))
	l.rotation = -0.06 # StickerTab's tilt
	l.position = Vector2(8, 12) * S
	return l

func button(text: String, color: Color, size: int) -> Control:
	return label(text, size, sticker(color, 14, 4, 12 if size > 12 else 9, 4 if size > 12 else 2))

func logo() -> Control:
	var colors = ["#ffb3d1", "#ffd1b3", "#fff1a8", "#b8f0c8", "#b3dcff", "#d6c2ff", "#ffb3d1", "#ffd1b3", "#b8f0c8"] # Toon pastels, as TitleScreen
	var size = 40 * S
	var outline = 6 * S
	var root = Control.new()
	var letters = []
	var x = 60
	var i = 0
	for ch in "Bytebloom":
		var w = font.get_string_size(ch, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var l = Label.new()
		l.text = ch
		l.add_theme_font_override("font", font)
		l.add_theme_font_size_override("font_size", size)
		l.add_theme_color_override("font_color", Color(colors[i % colors.size()]))
		l.add_theme_color_override("font_outline_color", INK)
		l.add_theme_constant_override("outline_size", outline)
		# frozen mid-hop: letters tilt and bob alternately, like the bouncing title
		l.position = Vector2(x, 60 + (10 if i % 2 == 0 else -6))
		l.pivot_offset = Vector2(w / 2, size * 0.7)
		l.rotation_degrees = -4 if i % 2 == 0 else 3
		var edge = l.duplicate()
		edge.add_theme_color_override("font_color", Color.WHITE)
		edge.add_theme_color_override("font_outline_color", Color.WHITE)
		edge.add_theme_constant_override("outline_size", outline + 4 * S)
		root.add_child(edge)
		letters.append(l)
		x += w + 4
		i += 1
	for l in letters:
		root.add_child(l) # after every edge, so no edge covers a neighbour
	return root

# A screenshot inside an in-game panel: ink frame with a thicker bottom, picture clipped to its rounded inside.
func framed(path: String) -> Control:
	var img = Image.load_from_file(path)
	if img.get_width() > 1440: # shots from a bigger window: same size as the rest
		img.resize(1440, img.get_height() * 1440 / img.get_width(), Image.INTERPOLATE_LANCZOS)
	img = img.get_region(Rect2i(0, 0, img.get_width(), img.get_height() - 6)) # the game's 2px letterbox strip at the bottom
	var w = img.get_width()
	var h = img.get_height()
	var border = 8
	var bottom = 18
	var radius = 40
	var frame = Panel.new()
	var fs = StyleBoxFlat.new()
	fs.bg_color = INK
	fs.anti_aliasing = true
	fs.set_corner_radius_all(radius + border)
	frame.add_theme_stylebox_override("panel", fs)
	frame.size = Vector2(w + border * 2, h + border + bottom)
	var clip = Panel.new()
	var cs = StyleBoxFlat.new()
	cs.bg_color = Color.WHITE
	cs.anti_aliasing = true
	cs.set_corner_radius_all(radius)
	clip.add_theme_stylebox_override("panel", cs)
	clip.clip_children = CanvasItem.CLIP_CHILDREN_ONLY
	clip.position = Vector2(border, border)
	clip.size = Vector2(w, h)
	var pic = TextureRect.new()
	pic.texture = ImageTexture.create_from_image(img)
	clip.add_child(pic)
	frame.add_child(clip)
	return frame

func save(node: Control, out: String):
	var vp = SubViewport.new()
	vp.transparent_bg = true
	vp.size = Vector2i(2000, 1200)
	vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(vp)
	vp.add_child(node)
	for f in 3:
		await process_frame
	await RenderingServer.frame_post_draw
	var img = vp.get_texture().get_image()
	img = img.get_region(img.get_used_rect().grow(2))
	# the transparent viewport gives premultiplied colour: undo it, or soft edges save as grey rings
	for y in img.get_height():
		for x in img.get_width():
			var c = img.get_pixel(x, y)
			if c.a > 0 and c.a < 1:
				img.set_pixel(x, y, Color(c.r / c.a, c.g / c.a, c.b / c.a, c.a))
	img.save_png(out)
	print("saved ", out, " ", img.get_size())
	vp.queue_free()
