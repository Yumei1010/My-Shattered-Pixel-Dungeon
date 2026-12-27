extends RefCounted


# 顺序对应存档中的页面位号。标题没有本局符文，使用未初始化时的默认卷轴。
static func check(root: Node, in_game: bool, rune := "kaunan") -> String:
	var icons := ["items/mastery", "icons/magnify", "icons/snake", "items/scroll_" + rune,
		"items/pasty", "items/trinket_cata", "items/tomb", "icons/magnify", "items/greataxe",
		"items/ring_emerald", "items/crystal_key", "icons/talent", "items/spirit_bow", "items/wand_firebolt"]
	var rows := root.find_children("Pagejournal_document_adventurers_guide_*" if in_game else "Read", "Button", true, false)
	if rows.size() != icons.size(): return "Unexpected guide length: %s" % rows.size()
	for index in icons.size():
		var row := rows[index] as Button
		var missing := in_game and index >= 7
		var expected := "items/guide_page" if missing else str(icons[index])
		var images := row.find_children("*", "TextureRect", false, false)
		if row.disabled != missing or images.size() != 1: return "Unexpected guide action %s" % index
		var image := images[0] as TextureRect
		if not image.texture or image.texture.resource_path != "res://resource/art/" + expected + ".tres":
			return "Guide page %s should show %s" % [index, expected]
		if missing and (row.modulate.to_html(false) != "999999" or image.stretch_mode != TextureRect.STRETCH_KEEP_CENTERED):
			return "Undiscovered chapter should use a dim, unscaled page"
	return ""
