using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using FocusMode = GazeDrivenDepthOfFieldPPv2.FocusMode;

namespace FocusWeave
{
    /// <summary>
    /// One head-locked draw after the scene's image effects. The guide never
    /// enters the blur pyramid, depth buffer, eye raycast or blank camera.
    /// </summary>
    internal sealed class FocusGripGuide : System.IDisposable
    {
        private readonly Camera _camera;
        private readonly Font _font;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly CommandBuffer _draw;
        private FocusMode _mode;
        private float _strength = -1f;
        private bool _dirty = true;

        private static readonly Color32 White = new Color32(242, 248, 255, 255);
        private static readonly Color32 Mint = new Color32(104, 240, 206, 255);
        private static readonly Color32 Muted = new Color32(194, 210, 230, 255);
        private static readonly Color32 Ink = new Color32(10, 26, 38, 255);
        private static readonly Color32 Track = new Color32(69, 88, 110, 255);

        public FocusGripGuide(Camera camera)
        {
            _camera = camera;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _mesh = new Mesh { name = "Focus controls", hideFlags = HideFlags.HideAndDontSave };
            _material = new Material(Resources.Load<Shader>("FocusGripGuide"))
                { hideFlags = HideFlags.HideAndDontSave };
            _draw = new CommandBuffer { name = "FocusWeave grip guide" };
            _camera.AddCommandBuffer(CameraEvent.AfterImageEffects, _draw);
            Font.textureRebuilt += OnFontRebuilt;
        }

        private void OnFontRebuilt(Font font)
        {
            if (font == _font) _dirty = true;
        }

        public void Draw(FocusMode mode, float strength)
        {
            if (_dirty || mode != _mode || strength != _strength)
            {
                _mode = mode;
                _strength = strength;
                Rebuild();
            }

            // Use the current head pose and let Unity project the same plane
            // for each eye. The panel center is 20 degrees above center, above the tracking warning and clear of floor targets.
            Transform head = _camera.transform;
            Matrix4x4 pose = Matrix4x4.TRS(head.position + head.rotation * new Vector3(0f, 0.58f, 1.6f),
                head.rotation, Vector3.one * 0.00086f);
            _draw.Clear();
            _draw.DrawMesh(_mesh, pose, _material, 0, 0);
        }

        private void Rebuild()
        {
            // Prime all glyphs together so an atlas resize cannot invalidate
            // the first line's UVs while laying out the second line.
            const string glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz 0123456789.,+\u00d7\u203a";
            _font.RequestCharactersInTexture(glyphs, 40, FontStyle.Bold);
            _font.RequestCharactersInTexture(glyphs, 46, FontStyle.Bold);
            _material.mainTexture = _font.material.mainTexture;

            using var vertices = new VertexHelper();
            Box(vertices, 0, 0, 1560, 234, new Color32(11, 23, 38, 244));
            Box(vertices, 146, 0, 3, 158, Track);
            Label(vertices, -610, 51, "LEFT GRIP", 40, Mint);
            Label(vertices, -332, 51, "Switch mode", 40, White);
            Mode(vertices, -646, 198, FocusMode.Off, "Normal");
            Label(vertices, -527, -43, "\u203a", 46, Muted);
            Mode(vertices, -349, 316, FocusMode.Monochrome, "Monochrome");
            Label(vertices, -171, -43, "\u203a", 46, Muted);
            Mode(vertices, -23, 268, FocusMode.Chromatic, "Chromatic");

            Label(vertices, 323, 51, "RIGHT GRIP", 40, Mint);
            Label(vertices, 613, 51, "Blur intensity", 40, White);
            if (_mode == FocusMode.Off)
            {
                Label(vertices, 463, -43, "Off in Normal", 46, Muted);
            }
            else
            {
                Label(vertices, 248, -43, _strength.ToString("0.0", CultureInfo.InvariantCulture) + "\u00d7", 46, White);
                for (int i = 0; i < 8; i++)
                    Box(vertices, 352 + i * 27, -43, 19, 43, _strength >= (i + 1) * 0.5f ? Mint : Track);
                float next = GazeDrivenDepthOfFieldPPv2.NextStrength(_strength);
                Label(vertices, 662, -43, "Next " + next.ToString("0.0", CultureInfo.InvariantCulture), 40, Muted);
            }

            vertices.FillMesh(_mesh);
            _dirty = false;
        }

        private void Mode(VertexHelper vertices, float x, float width, FocusMode mode, string label)
        {
            if (_mode == mode) Box(vertices, x, -43, width, 82, Mint);
            Label(vertices, x, -43, label, 46, _mode == mode ? Ink : White);
        }

        private void Label(VertexHelper vertices, float x, float y, string text, int size, Color32 color)
        {
            foreach (char ch in text)
                if (_font.GetCharacterInfo(ch, out var glyph, size, FontStyle.Bold))
                    x -= glyph.advance * 0.5f;

            _font.GetCharacterInfo('H', out var cap, size, FontStyle.Bold);
            float baseline = y - cap.maxY * 0.5f;
            foreach (char ch in text)
            {
                if (!_font.GetCharacterInfo(ch, out var glyph, size, FontStyle.Bold)) continue;
                if (ch != ' ')
                    Quad(vertices, x + glyph.minX, baseline + glyph.minY, x + glyph.maxX, baseline + glyph.maxY,
                        color, glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight);
                x += glyph.advance;
            }
        }

        private static void Box(VertexHelper vertices, float x, float y, float width, float height, Color32 color)
        {
            // Nonzero zw tells the shader to draw a rounded rectangle instead of a glyph.
            float w = width * 0.5f, h = height * 0.5f;
            Quad(vertices, x - w, y - h, x + w, y + h, color,
                new Vector4(-w, -h, w, h), new Vector4(-w, h, w, h),
                new Vector4(w, h, w, h), new Vector4(w, -h, w, h));
        }

        private static void Quad(VertexHelper vertices, float left, float bottom, float right, float top,
            Color32 color, Vector4 bl, Vector4 tl, Vector4 tr, Vector4 br)
        {
            int index = vertices.currentVertCount;
            vertices.AddVert(new Vector3(left, bottom), color, bl);
            vertices.AddVert(new Vector3(left, top), color, tl);
            vertices.AddVert(new Vector3(right, top), color, tr);
            vertices.AddVert(new Vector3(right, bottom), color, br);
            vertices.AddTriangle(index, index + 1, index + 2);
            vertices.AddTriangle(index + 2, index + 3, index);
        }

        public void Dispose()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (_camera != null) _camera.RemoveCommandBuffer(CameraEvent.AfterImageEffects, _draw);
            _draw.Release();
            if (Application.isPlaying)
            {
                Object.Destroy(_mesh);
                Object.Destroy(_material);
            }
            else
            {
                Object.DestroyImmediate(_mesh);
                Object.DestroyImmediate(_material);
            }
        }
    }
}
