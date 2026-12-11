// SPD 4.0.3 GameScene.update + SkinnedBlock UV offset; GPL-3.0-or-later.
// Copyright (C) 2012-2015 Oleg Dolya; 2014-2026 Evan Debenham.
shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform float elapsed_seconds = 0.0;
uniform vec2 surface_size_px = vec2(64.0);
uniform vec2 scroll_px_per_second = vec2(0.0, -5.0);
uniform vec2 initial_offset_px = vec2(0.0);
varying vec4 vertex_tint;
void vertex() { vertex_tint = COLOR; }
void fragment() {
	vec2 pixels = UV * surface_size_px + initial_offset_px + scroll_px_per_second * elapsed_seconds;
	// Exact periodic sampling; original textures and their import flags stay unchanged.
	COLOR = texture(TEXTURE, fract(pixels * TEXTURE_PIXEL_SIZE)) * vertex_tint;
}
