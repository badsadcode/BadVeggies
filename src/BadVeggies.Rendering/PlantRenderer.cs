using System.Numerics;
using System.Runtime.InteropServices;
using BadVeggies.Core;
using Silk.NET.OpenGL;

namespace BadVeggies.Rendering;

public enum ViewMode { Shaded, Wireframe, Overdraw }

public readonly record struct FrameStats(long Triangles, int DrawCalls, int Visible);

/// <param name="Lod">Level to show for a single plant, or <see cref="NoPlants"/>.</param>
/// <param name="Forest">Number of copies; 0 shows one plant.</param>
/// <param name="Clearing">Leaves out plants closer to the camera than this, in metres.</param>
/// <param name="Night">Moonlight, to see what glows.</param>
/// <param name="Spacing">Metres between copies; 0 derives it from the plant's width.</param>
public readonly record struct Scene(int Framebuffer, int Width, int Height, Vector3 Eye, Vector3 Target, float Distance,
    ViewMode Mode, int Lod, int Forest, float Time, bool Wind, float Spacing = 0, float Clearing = 0, bool Night = false)
{
    public const int NoPlants = -1;
}

/// <summary>Draws plants with instancing into a 4x MSAA target, then resolves to Avalonia's framebuffer. Works on GL 3.3 and GLES 3.0.</summary>
public sealed unsafe class PlantRenderer : IDisposable
{
    private const int Samples = 4;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Instance(Vector3 Position, float Scale, float Yaw);

    private sealed record GpuLod(uint Vao, uint LineVao, uint Vertices, uint Indices, uint Lines, uint Texture, uint NormalMap, uint GlowMap, float Glow, int Count, int LineCount, bool DoubleSided, float MaxDistance);

    private readonly GL _gl;
    private readonly uint _plantProgram, _groundProgram, _skyProgram, _resolveProgram, _emptyVao, _instances;
    private readonly List<GpuLod> _lods = [];
    private uint _msaa, _msaaColor, _msaaDepth, _resolve, _resolveTexture;
    private (int Width, int Height) _size;
    private Vector3 _boundsMin, _boundsMax;
    private Instance[] _forest = [];
    private float _forestSpacing;

    /// <summary>Times every <see cref="Render"/> call on the GPU.</summary>
    public GpuTimer Timer { get; }

    public PlantRenderer(Func<string, nint> getProcAddress, bool es)
    {
        _gl = GL.GetApi(getProcAddress);
        Timer = new GpuTimer(_gl, es);
        string header = es ? "#version 300 es\nprecision highp float;\n" : "#version 330 core\n";
        _plantProgram = Program(header, Shaders.PlantVertex, Shaders.PlantFragment);
        _groundProgram = Program(header, Shaders.GroundVertex, Shaders.GroundFragment);
        _skyProgram = Program(header, Shaders.FullscreenVertex, Shaders.SkyFragment);
        _resolveProgram = Program(header, Shaders.FullscreenVertex, Shaders.ResolveFragment);
        _emptyVao = _gl.GenVertexArray();
        _instances = _gl.GenBuffer();
    }

    public void Upload(IReadOnlyList<PlantLod> lods)
    {
        ReleaseLods();
        (_boundsMin, _boundsMax) = lods[0].Mesh.Bounds();
        foreach (var lod in lods) _lods.Add(Create(lod));
        _forest = [];
    }

    private GpuLod Create(PlantLod lod)
    {
        var mesh = lod.Mesh;
        var lines = new int[mesh.Indices.Length * 2];
        for (int i = 0, o = 0; i < mesh.Indices.Length; i += 3)
            for (int e = 0; e < 3; e++) { lines[o++] = mesh.Indices[i + e]; lines[o++] = mesh.Indices[i + (e + 1) % 3]; }

        uint vertices = Buffer<Vertex>(BufferTargetARB.ArrayBuffer, mesh.Vertices);
        uint indices = Buffer<int>(BufferTargetARB.ArrayBuffer, mesh.Indices);
        uint lineIndices = Buffer<int>(BufferTargetARB.ArrayBuffer, lines);
        return new GpuLod(Vao(vertices, indices), Vao(vertices, lineIndices), vertices, indices, lineIndices,
            mesh.Texture is { } t ? Texture(t) : 0, mesh.NormalMap is { } m ? Texture(m, InternalFormat.Rgba8) : 0,
            mesh.GlowMap is { } g ? Texture(g) : 0, mesh.GlowMap is null ? 0 : mesh.Glow, mesh.Indices.Length, lines.Length, mesh.DoubleSided, lod.MaxDistance);
    }

    private uint Vao(uint vertices, uint indices)
    {
        uint vao = _gl.GenVertexArray();
        _gl.BindVertexArray(vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vertices);
        uint stride = (uint)sizeof(Vertex);
        int[] sizes = [3, 3, 3, 2, 2];
        nint offset = 0;
        for (uint i = 0; i < sizes.Length; i++)
        {
            _gl.EnableVertexAttribArray(i);
            _gl.VertexAttribPointer(i, sizes[i], VertexAttribPointerType.Float, false, stride, (void*)offset);
            offset += sizes[i] * sizeof(float);
        }
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
        for (uint i = 5; i <= 6; i++)
        {
            _gl.EnableVertexAttribArray(i);
            _gl.VertexAttribPointer(i, i == 5 ? 4 : 1, VertexAttribPointerType.Float, false, (uint)sizeof(Instance), (void*)(i == 5 ? 0 : 16));
            _gl.VertexAttribDivisor(i, 1);
        }
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, indices);
        _gl.BindVertexArray(0);
        return vao;
    }

    private uint Texture(Image image, InternalFormat format = InternalFormat.Srgb8Alpha8)
    {
        uint texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        fixed (byte* p = image.Pixels)
            _gl.TexImage2D(TextureTarget.Texture2D, 0, format, (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        _gl.GenerateMipmap(TextureTarget.Texture2D);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(image.Pixelated ? TextureMinFilter.NearestMipmapLinear : TextureMinFilter.LinearMipmapLinear));
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)(image.Pixelated ? TextureMagFilter.Nearest : TextureMagFilter.Linear));
        return texture;
    }

    public FrameStats Render(in Scene s)
    {
        EnsureTargets(s.Width, s.Height);
        Timer.Begin();
        bool overdraw = s.Mode == ViewMode.Overdraw;
        float near = MathF.Max(s.Distance * 0.02f, 0.01f), far = s.Distance * 60 + 100;
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(0.7f, s.Width / (float)s.Height, near, far);
        var viewProjection = Matrix4x4.CreateLookAt(s.Eye, s.Target, Vector3.UnitY) * projection;

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaa);
        _gl.Viewport(0, 0, (uint)s.Width, (uint)s.Height);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.Disable(EnableCap.Blend);
        _gl.ColorMask(true, true, true, true);
        _gl.DepthMask(true);
        _gl.ClearColor(0, 0, 0, 1);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        _gl.FrontFace(FrontFaceDirection.Ccw);
        _gl.CullFace(TriangleFace.Back);

        var footprint = new Vector2(_boundsMax.X - _boundsMin.X, _boundsMax.Z - _boundsMin.Z);
        if (!overdraw)
        {
            _gl.Disable(EnableCap.CullFace);
            _gl.Disable(EnableCap.DepthTest);
            _gl.UseProgram(_skyProgram);
            _gl.Uniform1(At(_skyProgram, "uNight"), s.Night ? 1 : 0);
            _gl.BindVertexArray(_emptyVao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Lequal);
            _gl.UseProgram(_groundProgram);
            _gl.Uniform1(At(_groundProgram, "uNight"), s.Night ? 1 : 0);
            Set(_groundProgram, "uViewProjection", viewProjection);
            Set(_groundProgram, "uEye", s.Eye);
            _gl.Uniform1(At(_groundProgram, "uSize"), s.Distance * 25 + 20);
            _gl.Uniform1(At(_groundProgram, "uFade"), s.Distance * (s.Forest > 0 ? 8 : 3));
            _gl.Uniform1(At(_groundProgram, "uShadow"), s.Forest > 0 ? 0 : footprint.Length() * 0.32f);
            _gl.BindVertexArray(_emptyVao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        }

        _gl.UseProgram(_plantProgram);
        Set(_plantProgram, "uViewProjection", viewProjection);
        Set(_plantProgram, "uEye", s.Eye);
        _gl.Uniform1(At(_plantProgram, "uTime"), s.Time);
        _gl.Uniform1(At(_plantProgram, "uWind"), s.Wind ? _boundsMax.Y : 0);
        _gl.Uniform1(At(_plantProgram, "uFog"), s.Forest > 0 ? s.Distance * 12 : 0);
        _gl.Uniform1(At(_plantProgram, "uMode"), (int)s.Mode);
        _gl.Uniform1(At(_plantProgram, "uTexture"), 0);
        _gl.Uniform1(At(_plantProgram, "uNormalMap"), 1);
        _gl.Uniform1(At(_plantProgram, "uGlowMap"), 2);
        _gl.Uniform1(At(_plantProgram, "uNight"), s.Night ? 1 : 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        if (overdraw)
        {
            // Every layer adds one step, hidden ones included: the worst case, independent of draw order.
            _gl.Disable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.One, BlendingFactor.One);
        }

        long triangles = 0;
        int draws = 0, visible = 0;
        if (s.Lod == Scene.NoPlants) { }
        else if (s.Forest == 0)
        {
            Draw(_lods[s.Lod], [new Instance(Vector3.Zero, 1, 0)], s.Mode);
        }
        else
        {
            var buckets = Sort(s, viewProjection, projection, footprint);
            for (int i = 0; i < buckets.Length; i++)
                if (buckets[i].Count > 0) Draw(_lods[i], CollectionsMarshal.AsSpan(buckets[i]), s.Mode);
        }

        // Resolve MSAA, then tone-map (or colour the overdraw counts) into Avalonia's framebuffer.
        _gl.Disable(EnableCap.Blend);
        _gl.Disable(EnableCap.SampleAlphaToCoverage);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.DepthTest);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _msaa);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _resolve);
        _gl.BlitFramebuffer(0, 0, s.Width, s.Height, 0, 0, s.Width, s.Height, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)s.Framebuffer);
        _gl.Viewport(0, 0, (uint)s.Width, (uint)s.Height);
        _gl.UseProgram(_resolveProgram);
        _gl.Uniform1(At(_resolveProgram, "uImage"), 0);
        _gl.Uniform1(At(_resolveProgram, "uOverdraw"), overdraw ? 1 : 0);
        _gl.BindTexture(TextureTarget.Texture2D, _resolveTexture);
        _gl.BindVertexArray(_emptyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);
        _gl.BindTexture(TextureTarget.Texture2D, 0);
        _gl.UseProgram(0);
        Timer.End();
        var error = _gl.GetError();
        if (error != GLEnum.NoError) throw new InvalidOperationException($"OpenGL error {error} while drawing.");
        return new FrameStats(triangles, draws, visible);

        void Draw(GpuLod lod, ReadOnlySpan<Instance> instances, ViewMode mode)
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
            fixed (Instance* p = instances)
                _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(instances.Length * sizeof(Instance)), p, BufferUsageARB.StreamDraw);
            if (lod.DoubleSided) _gl.Disable(EnableCap.CullFace); else _gl.Enable(EnableCap.CullFace);
            bool cutout = lod.Texture != 0 && mode == ViewMode.Shaded;
            if (cutout) _gl.Enable(EnableCap.SampleAlphaToCoverage); else _gl.Disable(EnableCap.SampleAlphaToCoverage);
            _gl.Uniform1(At(_plantProgram, "uCutout"), cutout ? 1 : 0);
            _gl.Uniform1(At(_plantProgram, "uRelief"), lod.NormalMap != 0 ? 1 : 0);
            _gl.ActiveTexture(TextureUnit.Texture1);
            _gl.BindTexture(TextureTarget.Texture2D, lod.NormalMap);
            _gl.Uniform1(At(_plantProgram, "uGlow"), lod.Glow);
            _gl.ActiveTexture(TextureUnit.Texture2);
            _gl.BindTexture(TextureTarget.Texture2D, lod.GlowMap);
            _gl.ActiveTexture(TextureUnit.Texture0);
            _gl.BindTexture(TextureTarget.Texture2D, lod.Texture);
            bool wire = mode == ViewMode.Wireframe;
            _gl.BindVertexArray(wire ? lod.LineVao : lod.Vao);
            _gl.DrawElementsInstanced(wire ? PrimitiveType.Lines : PrimitiveType.Triangles, (uint)(wire ? lod.LineCount : lod.Count),
                DrawElementsType.UnsignedInt, null, (uint)instances.Length);
            triangles += (long)lod.Count / 3 * instances.Length;
            visible += instances.Length;
            draws++;
        }
    }

    /// <summary>Drops plants outside the view and puts the rest into one bucket per level.</summary>
    private List<Instance>[] Sort(in Scene s, Matrix4x4 viewProjection, Matrix4x4 projection, Vector2 footprint)
    {
        float spacing = s.Spacing > 0 ? s.Spacing : MathF.Max(footprint.X, footprint.Y) * 0.95f;
        if (_forest.Length != s.Forest || _forestSpacing != spacing) (_forest, _forestSpacing) = (Plant(s.Forest, spacing), spacing);
        var buckets = new List<Instance>[_lods.Count];
        for (int i = 0; i < buckets.Length; i++) buckets[i] = [];
        float radius = Vector3.Distance(_boundsMin, _boundsMax) / 2 * 1.2f;
        var middle = new Vector3(0, (_boundsMin.Y + _boundsMax.Y) / 2, 0);
        foreach (var instance in _forest)
        {
            if (new Vector2(instance.Position.X - s.Eye.X, instance.Position.Z - s.Eye.Z).Length() < s.Clearing) continue;
            var clip = Vector4.Transform(instance.Position + middle, viewProjection);
            if (clip.W < -radius || MathF.Abs(clip.X) > clip.W + radius * (projection.M11 + 1) || MathF.Abs(clip.Y) > clip.W + radius * (projection.M22 + 1)) continue;
            float distance = Vector3.Distance(instance.Position + middle, s.Eye);
            int lod = 0;
            while (lod < _lods.Count - 1 && distance > _lods[lod].MaxDistance) lod++;
            buckets[lod].Add(instance);
        }
        return buckets;
    }

    private static Instance[] Plant(int count, float spacing)
    {
        var rng = new Rng(99);
        int side = (int)MathF.Ceiling(MathF.Sqrt(count));
        var result = new Instance[count];
        for (int i = 0; i < count; i++)
            result[i] = new Instance(
                new Vector3(i % side - side / 2f + rng.Signed() * 0.4f, 0, i / side - side / 2f + rng.Signed() * 0.4f) * spacing,
                rng.Range(0.8f, 1.2f), rng.Range(0, MathF.Tau));
        return result;
    }

    private void EnsureTargets(int width, int height)
    {
        if (_size == (width, height)) return;
        ReleaseTargets();
        _size = (width, height);
        _msaaColor = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _msaaColor);
        _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, InternalFormat.Rgba8, (uint)width, (uint)height);
        _msaaDepth = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _msaaDepth);
        _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, InternalFormat.DepthComponent24, (uint)width, (uint)height);
        _msaa = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaa);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _msaaColor);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _msaaDepth);
        Check();
        _resolveTexture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _resolveTexture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _resolve = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _resolve);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _resolveTexture, 0);
        Check();

        void Check()
        {
            var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if (status != GLEnum.FramebufferComplete) throw new InvalidOperationException($"Framebuffer incomplete: {status}");
        }
    }

    private uint Buffer<T>(BufferTargetARB target, T[] data) where T : unmanaged
    {
        uint buffer = _gl.GenBuffer();
        _gl.BindBuffer(target, buffer);
        fixed (T* p = data) _gl.BufferData(target, (nuint)(data.Length * sizeof(T)), p, BufferUsageARB.StaticDraw);
        return buffer;
    }

    private uint Program(string header, string vertex, string fragment)
    {
        uint program = _gl.CreateProgram();
        foreach (var (type, source) in new[] { (ShaderType.VertexShader, vertex), (ShaderType.FragmentShader, fragment) })
        {
            uint shader = _gl.CreateShader(type);
            _gl.ShaderSource(shader, header + source);
            _gl.CompileShader(shader);
            if (_gl.GetShader(shader, ShaderParameterName.CompileStatus) == 0) throw new InvalidOperationException($"{type}: {_gl.GetShaderInfoLog(shader)}");
            _gl.AttachShader(program, shader);
            _gl.DeleteShader(shader);
        }
        _gl.LinkProgram(program);
        if (_gl.GetProgram(program, ProgramPropertyARB.LinkStatus) == 0) throw new InvalidOperationException(_gl.GetProgramInfoLog(program));
        return program;
    }

    private int At(uint program, string name) => _gl.GetUniformLocation(program, name);
    private void Set(uint program, string name, Matrix4x4 value) => _gl.UniformMatrix4(At(program, name), 1, false, (float*)&value);
    private void Set(uint program, string name, Vector3 value) => _gl.Uniform3(At(program, name), value.X, value.Y, value.Z);

    private void ReleaseLods()
    {
        foreach (var l in _lods)
        {
            _gl.DeleteVertexArray(l.Vao); _gl.DeleteVertexArray(l.LineVao);
            _gl.DeleteBuffer(l.Vertices); _gl.DeleteBuffer(l.Indices); _gl.DeleteBuffer(l.Lines);
            if (l.Texture != 0) _gl.DeleteTexture(l.Texture);
            if (l.NormalMap != 0) _gl.DeleteTexture(l.NormalMap);
            if (l.GlowMap != 0) _gl.DeleteTexture(l.GlowMap);
        }
        _lods.Clear();
    }

    private void ReleaseTargets()
    {
        if (_msaa == 0) return;
        _gl.DeleteFramebuffer(_msaa); _gl.DeleteFramebuffer(_resolve);
        _gl.DeleteRenderbuffer(_msaaColor); _gl.DeleteRenderbuffer(_msaaDepth);
        _gl.DeleteTexture(_resolveTexture);
        _msaa = 0;
        _size = default;
    }

    public void Dispose()
    {
        Timer.Dispose();
        ReleaseLods();
        ReleaseTargets();
        _gl.DeleteProgram(_plantProgram); _gl.DeleteProgram(_groundProgram); _gl.DeleteProgram(_skyProgram); _gl.DeleteProgram(_resolveProgram);
        _gl.DeleteVertexArray(_emptyVao);
        _gl.DeleteBuffer(_instances);
        _gl.Dispose();
    }
}
