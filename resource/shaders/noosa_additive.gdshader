// SPD 4.0.3 NoosaScript + Blending light mode; GPL-3.0-or-later.
// Copyright (C) 2012-2015 Oleg Dolya; 2014-2026 Evan Debenham.
shader_type canvas_item;
render_mode unshaded, blend_add;
uniform vec4 color_mul = vec4(1.0);
uniform vec4 color_add = vec4(0.0);
varying vec4 vertex_tint;
void vertex() { vertex_tint = COLOR; }
void fragment() { COLOR = (texture(TEXTURE, UV) * color_mul + color_add) * vertex_tint; }
