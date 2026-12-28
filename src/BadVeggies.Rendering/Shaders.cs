namespace BadVeggies.Rendering;

/// <summary>Shared by desktop GL 3.3 and GLES 3.0; the renderer adds the version header.</summary>
internal static class Shaders
{
    private const string Sky = """
        uniform int uNight;
        #define HORIZON (uNight == 1 ? vec3(0.085, 0.105, 0.15) : vec3(0.235, 0.285, 0.265))
        """;

    public const string PlantVertex = """
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec3 aColor;
        layout(location = 3) in vec2 aUv;
        layout(location = 4) in vec2 aWind;
        layout(location = 5) in vec4 aInstance;
        layout(location = 6) in float aYaw;
        uniform mat4 uViewProjection;
        uniform float uTime;
        uniform float uWind; // plant height, 0 = calm
        out vec3 vNormal;
        out vec3 vColor;
        out vec2 vUv;
        out vec3 vWorld;
        vec3 turn(vec3 p) { float s = sin(aYaw), c = cos(aYaw); return vec3(c * p.x + s * p.z, p.y, c * p.z - s * p.x); }
        void main() {
            vec3 world = turn(aPosition) * aInstance.w + aInstance.xyz;
            float gust = sin(uTime * 1.3 + aInstance.x * 0.35 + aInstance.z * 0.2) * 0.6 + 0.4;
            world.xz += vec2(0.8, 0.45) * aWind.x * uWind * 0.045 * gust;
            vec3 q = aPosition / max(uWind, 0.001) * 25.0;
            world += vec3(sin(uTime * 4.1 + q.y + q.x), sin(uTime * 3.3 + q.z), cos(uTime * 3.7 + q.x)) * aWind.y * uWind * 0.004;
            vNormal = turn(aNormal);
            vColor = aColor;
            vUv = aUv;
            vWorld = world;
            gl_Position = uViewProjection * vec4(world, 1.0);
        }
        """;

    public const string PlantFragment = Sky + """

        in vec3 vNormal;
        in vec3 vColor;
        in vec2 vUv;
        in vec3 vWorld;
        uniform sampler2D uTexture;
        uniform sampler2D uNormalMap;
        uniform int uRelief;
        uniform sampler2D uGlowMap;
        uniform float uGlow; // 0 = none
        uniform vec3 uEye;
        uniform float uFog;
        uniform int uMode;
        uniform int uCutout;
        out vec4 oColor;
        // Tangents from screen-space derivatives, so vertices don't have to carry any.
        vec3 relief(vec3 n) {
            vec3 dx = dFdx(vWorld), dy = dFdy(vWorld);
            vec2 tx = dFdx(vUv), ty = dFdy(vUv);
            vec3 px = cross(dy, n), py = cross(n, dx);
            vec3 t = px * tx.x + py * ty.x, b = px * tx.y + py * ty.y;
            float size = max(dot(t, t), dot(b, b));
            if (size < 1e-20) return n;
            vec3 m = texture(uNormalMap, vUv).xyz * 2.0 - 1.0;
            // v runs down the picture, green points up.
            return normalize((t * m.x - b * m.y) * inversesqrt(size) + n * m.z);
        }
        void main() {
            if (uMode == 2) { oColor = vec4(1.0 / 32.0, 0.0, 0.0, 1.0); return; }
            if (uMode == 1) { oColor = vec4(sqrt(vColor * 1.4 + 0.12), 1.0); return; }
            vec4 texel = vec4(1.0);
            if (uCutout == 1) {
                texel = texture(uTexture, vUv);
                // Sharpened alpha becomes MSAA coverage: smooth leaf edges without sorting or blending.
                texel.a = clamp((texel.a - 0.4) / max(fwidth(texel.a), 0.001) + 0.5, 0.0, 1.0);
                if (texel.a < 0.05) discard;
            }
            // Same rule as glTF viewers and engines: back faces use the flipped normal.
            vec3 n = normalize(gl_FrontFacing ? vNormal : -vNormal);
            if (uRelief == 1) n = relief(n);
            vec3 sun = normalize(vec3(-0.5, 0.8, 0.6));
            vec3 light = vec3(1.75, 1.6, 1.3) * max(dot(n, sun), 0.0) + vec3(0.42, 0.5, 0.6) * (0.7 + 0.3 * n.y);
            if (uNight == 1) light *= vec3(0.035, 0.055, 0.1);
            vec3 c = vColor * texel.rgb * light;
            if (uGlow > 0.0) c += texture(uGlowMap, vUv).rgb * uGlow;
            if (uFog > 0.0) c = mix(c, HORIZON * HORIZON, 1.0 - exp(-distance(vWorld, uEye) / uFog * 0.7));
            oColor = vec4(sqrt(c), texel.a); // stored as square root: keeps dark greens smooth in 8 bits
        }
        """;

    public const string GroundVertex = """
        uniform mat4 uViewProjection;
        uniform vec3 uEye;
        uniform float uSize;
        out vec3 vWorld;
        void main() {
            vec2 c = vec2(gl_VertexID == 1 || gl_VertexID == 2 || gl_VertexID == 4 ? 1.0 : -1.0, gl_VertexID == 2 || gl_VertexID == 4 || gl_VertexID == 5 ? 1.0 : -1.0);
            vWorld = vec3(c.x * uSize + uEye.x, 0.0, c.y * uSize + uEye.z);
            gl_Position = uViewProjection * vec4(vWorld, 1.0);
        }
        """;

    public const string GroundFragment = Sky + """

        in vec3 vWorld;
        uniform vec3 uEye;
        uniform float uFade;
        uniform float uShadow;
        out vec4 oColor;
        void main() {
            vec2 cell = abs(fract(vWorld.xz - 0.5) - 0.5) / fwidth(vWorld.xz);
            float line = 1.0 - min(min(cell.x, cell.y), 1.0);
            line *= clamp(1.0 - max(fwidth(vWorld.x), fwidth(vWorld.z)) * 4.0, 0.0, 1.0);
            vec3 c = vec3(0.30, 0.345, 0.30) + line * 0.035;
            if (uNight == 1) c *= vec3(0.24, 0.29, 0.38);
            if (uShadow > 0.0) c *= 1.0 - 0.45 * exp(-dot(vWorld.xz, vWorld.xz) / (uShadow * uShadow));
            float d = distance(vWorld, uEye) / uFade;
            oColor = vec4(mix(c, HORIZON, 1.0 - exp(-d * d)), 1.0);
        }
        """;

    public const string FullscreenVertex = """
        out vec2 vUv;
        void main() {
            vUv = vec2(gl_VertexID == 1 ? 2.0 : 0.0, gl_VertexID == 2 ? 2.0 : 0.0);
            gl_Position = vec4(vUv * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    public const string SkyFragment = Sky + """

        in vec2 vUv;
        out vec4 oColor;
        void main() { oColor = vec4(mix(HORIZON, uNight == 1 ? vec3(0.03, 0.04, 0.075) : vec3(0.12, 0.15, 0.145), clamp(vUv.y * 1.5 - 0.5, 0.0, 1.0)), 1.0); }
        """;

    public const string ResolveFragment = """
        in vec2 vUv;
        uniform sampler2D uImage;
        uniform int uOverdraw;
        out vec4 oColor;
        void main() {
            vec3 c = texture(uImage, vUv).rgb;
            if (uOverdraw == 1) {
                float layers = c.r * 32.0;
                vec3 heat = mix(vec3(0.10, 0.22, 0.30), vec3(0.20, 0.62, 0.42), clamp((layers - 1.0) / 2.0, 0.0, 1.0));
                heat = mix(heat, vec3(0.96, 0.80, 0.25), clamp((layers - 3.0) / 3.0, 0.0, 1.0));
                heat = mix(heat, vec3(0.90, 0.22, 0.14), clamp((layers - 6.0) / 5.0, 0.0, 1.0));
                heat = mix(heat, vec3(1.0), clamp((layers - 12.0) / 12.0, 0.0, 1.0));
                c = mix(vec3(0.055, 0.065, 0.06), heat, clamp(layers, 0.0, 1.0));
            } else c = pow(c, vec3(0.91)); // from square root to sRGB
            oColor = vec4(c, 1.0);
        }
        """;
}
