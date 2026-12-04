shader_type canvas_item;

uniform float sway_clock = 0.0;
varying vec4 paint_tint;

void vertex() { paint_tint = COLOR; }

void fragment() {
    // Paint stays the actual bitmap: only resample a small open-water patch,
    // feathered above the foreground rail and below the horizon.
    vec2 point = UV;
    float open_water = smoothstep(0.66, 0.85, point.x)
        * smoothstep(0.51, 0.58, point.y)
        * (1.0 - smoothstep(0.72, 0.82, point.y));
    vec2 swell = vec2(sin(point.y * 88.0 + sway_clock * 1.7), sin(point.x * 24.0 + point.y * 46.0 - sway_clock * 1.2));
    vec2 sample_at = clamp(point + swell * open_water * vec2(0.0033, 0.0024), vec2(0.0), vec2(1.0));
    COLOR = texture(TEXTURE, sample_at) * paint_tint;
}
