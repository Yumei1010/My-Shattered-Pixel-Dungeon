// SPD 4.0.3 NoosaScript / Visual / CharSprite; GPL-3.0-or-later.
// Copyright (C) 2012-2015 Oleg Dolya; 2014-2026 Evan Debenham.
shader_type canvas_item;
render_mode unshaded, blend_mix;

uniform vec4 color_mul = vec4(1.0);
uniform vec4 color_add = vec4(0.0);
uniform float brightness = 1.0;
uniform float elapsed_seconds = 0.0;
uniform float flash_duration = 0.0;
uniform float fade_duration = 0.0;
uniform float fade_from = 1.0;
uniform float fade_to = 1.0;
varying vec4 vertex_tint;

void vertex() { vertex_tint = COLOR; }

void fragment() {
	vec4 multiplier = color_mul;
	vec4 addition = color_add;
	multiplier.rgb *= brightness;
	if (flash_duration > 0.0 && elapsed_seconds >= 0.0 && elapsed_seconds < flash_duration) {
		addition.rgb = vec3(1.0);
	}
	if (fade_duration > 0.0) {
		multiplier.a *= mix(fade_from, fade_to, clamp(elapsed_seconds / fade_duration, 0.0, 1.0));
	}
	COLOR = (texture(TEXTURE, UV) * multiplier + addition) * vertex_tint;
}
