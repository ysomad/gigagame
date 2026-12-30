// Black outside a round lens as tall as the screen, darkening towards its rim; alpha below 1 darkens evenly.
shader_type canvas_item;

uniform float alpha = 0.0;
uniform float aspect = 1.0;
uniform float lens_share;
uniform float vignette_width = 0.14;
uniform float vignette_alpha = 0.55;

void fragment() {
    vec2 offset = (UV - 0.5) * vec2(aspect, 1.0);
    float lens = length(offset) / (0.5 * lens_share);
    float edge = fwidth(lens);
    float rim = clamp((lens - 1.0 + vignette_width) / vignette_width, 0.0, 1.0);
    float mask = mix(vignette_alpha * rim * rim, 1.0, smoothstep(1.0 - edge, 1.0, lens));
    COLOR = vec4(0.0, 0.0, 0.0, alpha < 1.0 ? alpha : mask);
}
