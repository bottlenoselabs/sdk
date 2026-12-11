// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

internal sealed unsafe class ImGuiRenderer2D : IDisposable
{
    private const float ColorChannelMaximum = 255;

    private readonly SDL_Renderer* _renderer;
    private readonly HashSet<IntPtr> _textures = [];
    private Vector2[] _positions = [];
    private SDL_FColor[] _colors = [];

    public ImGuiRenderer2D(SDL_Renderer* renderer)
    {
        _renderer = renderer;
    }

    public void Draw(ImDrawData* drawData)
    {
        UpdateTextures(drawData);
        int outputWidth;
        int outputHeight;
        if (drawData->TotalVtxCount == 0 || !SDL_GetRenderOutputSize(_renderer, &outputWidth, &outputHeight) ||
            drawData->DisplaySize.X <= 0 || drawData->DisplaySize.Y <= 0)
        {
            return;
        }

        var outputSize = new Vector2(outputWidth, outputHeight);
        var state = SaveState();
        _ = SDL_SetRenderTarget(_renderer, null);
        _ = SDL_SetRenderLogicalPresentation(_renderer, 0, 0, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_DISABLED);
        _ = SDL_SetRenderScale(_renderer, 1, 1);
        _ = SDL_SetRenderViewport(_renderer, null);
        var pixelsPerUnit = outputSize / drawData->DisplaySize;
        for (var i = 0; i < drawData->CmdLists.Size; i++)
        {
            DrawList(drawData->CmdLists.Data[i], drawData->DisplayPos, pixelsPerUnit, outputSize);
        }

        RestoreState(state);
    }

    public void Dispose()
    {
        foreach (var texture in _textures)
        {
            SDL_DestroyTexture((SDL_Texture*)texture);
        }

        _textures.Clear();
    }

    private void DrawList(
        ImDrawList* list,
        Vector2 displayPosition,
        Vector2 pixelsPerUnit,
        Vector2 outputSize)
    {
        var vertexCount = list->VtxBuffer.Size;
        if (_positions.Length < vertexCount)
        {
            _positions = new Vector2[vertexCount + (vertexCount / 2)];
            _colors = new SDL_FColor[_positions.Length];
        }

        var vertices = new ReadOnlySpan<ImDrawVert>(list->VtxBuffer.Data, vertexCount);
        for (var i = 0; i < vertices.Length; i++)
        {
            _positions[i] = (vertices[i].pos - displayPosition) * pixelsPerUnit;
            _colors[i] = ToColor(vertices[i].col);
        }

        fixed (Vector2* positions = _positions)
        fixed (SDL_FColor* colors = _colors)
        {
            for (var i = 0; i < list->CmdBuffer.Size; i++)
            {
                DrawCommand(list, &list->CmdBuffer.Data[i], positions, colors, displayPosition, pixelsPerUnit, outputSize);
            }
        }
    }

    private void DrawCommand(
        ImDrawList* list,
        ImDrawCmd* command,
        Vector2* positions,
        SDL_FColor* colors,
        Vector2 displayPosition,
        Vector2 pixelsPerUnit,
        Vector2 outputSize)
    {
        var texture = (SDL_Texture*)(ulong)ImDrawCmd_GetTexID(command);
        if (command->UserCallback.Pointer != null || texture == null)
        {
            return;
        }

        var clip = command->ClipRect;
        var minimum = Vector2.Clamp((new Vector2(clip.X, clip.Y) - displayPosition) * pixelsPerUnit, Vector2.Zero, outputSize);
        var maximum = Vector2.Clamp((new Vector2(clip.Z, clip.W) - displayPosition) * pixelsPerUnit, Vector2.Zero, outputSize);
        var clipRectangle = new SDL_Rect { x = (int)minimum.X, y = (int)minimum.Y, w = (int)maximum.X - (int)minimum.X, h = (int)maximum.Y - (int)minimum.Y };
        if (clipRectangle.w <= 0 || clipRectangle.h <= 0)
        {
            return;
        }

        _ = SDL_SetRenderClipRect(_renderer, &clipRectangle);
        var firstVertex = (int)command->VtxOffset;
        var vertices = list->VtxBuffer.Data + firstVertex;
        _ = SDL_RenderGeometryRaw(
            _renderer,
            texture,
            (float*)(positions + firstVertex),
            sizeof(Vector2),
            colors + firstVertex,
            sizeof(SDL_FColor),
            (float*)&vertices->uv,
            sizeof(ImDrawVert),
            list->VtxBuffer.Size - firstVertex,
            list->IdxBuffer.Data + command->IdxOffset,
            (int)command->ElemCount,
            sizeof(ushort));
    }

    private static SDL_FColor ToColor(uint color)
    {
        var channels = new Vector4(color & 0xFF, (color >> 8) & 0xFF, (color >> 16) & 0xFF, color >> 24) / ColorChannelMaximum;
        return new SDL_FColor { r = channels.X, g = channels.Y, b = channels.Z, a = channels.W };
    }

    private RendererState SaveState()
    {
        var state = new RendererState
        {
            Target = SDL_GetRenderTarget(_renderer),
            IsViewportSet = SDL_RenderViewportSet(_renderer),
            IsClipped = SDL_RenderClipEnabled(_renderer)
        };
        _ = SDL_GetRenderLogicalPresentation(_renderer, &state.LogicalWidth, &state.LogicalHeight, &state.LogicalPresentation);
        _ = SDL_GetRenderScale(_renderer, &state.Scale.X, &state.Scale.Y);
        _ = SDL_GetRenderViewport(_renderer, &state.Viewport);
        _ = SDL_GetRenderClipRect(_renderer, &state.Clip);
        return state;
    }

    private void RestoreState(RendererState state)
    {
        _ = SDL_SetRenderTarget(_renderer, state.Target);
        _ = SDL_SetRenderLogicalPresentation(_renderer, state.LogicalWidth, state.LogicalHeight, state.LogicalPresentation);
        _ = SDL_SetRenderScale(_renderer, state.Scale.X, state.Scale.Y);
        _ = SDL_SetRenderViewport(_renderer, state.IsViewportSet ? &state.Viewport : null);
        _ = SDL_SetRenderClipRect(_renderer, state.IsClipped ? &state.Clip : null);
    }

    private void UpdateTextures(ImDrawData* drawData)
    {
        if (drawData->Textures == null)
        {
            return;
        }

        for (var i = 0; i < drawData->Textures->Size; i++)
        {
            var texture = drawData->Textures->Data[i];
            switch (texture->Status)
            {
                case ImTextureStatus.ImTextureStatus_WantCreate:
                case ImTextureStatus.ImTextureStatus_WantUpdates:
                    UploadTexture(texture);
                    break;

                case ImTextureStatus.ImTextureStatus_WantDestroy when texture->UnusedFrames > 0:
                    var handle = (IntPtr)(ulong)texture->TexID;
                    SDL_DestroyTexture((SDL_Texture*)handle);
                    _ = _textures.Remove(handle);
                    ImTextureData_SetTexID(texture, 0);
                    ImTextureData_SetStatus(texture, ImTextureStatus.ImTextureStatus_Destroyed);
                    break;
            }
        }
    }

    private void UploadTexture(ImTextureData* data)
    {
        var texture = (SDL_Texture*)(ulong)data->TexID;
        if (texture == null)
        {
            texture = SDL_CreateTexture(_renderer, SDL_PixelFormat.SDL_PIXELFORMAT_RGBA32, SDL_TextureAccess.SDL_TEXTUREACCESS_STATIC, data->Width, data->Height);
            if (texture == null)
            {
                return;
            }

            _ = SDL_SetTextureBlendMode(texture, SDL_BLENDMODE_BLEND);
            _ = SDL_SetTextureScaleMode(texture, SDL_ScaleMode.SDL_SCALEMODE_LINEAR);
            _ = _textures.Add((IntPtr)texture);
            ImTextureData_SetTexID(data, (ulong)texture);
        }

        _ = SDL_UpdateTexture(texture, null, ImTextureData_GetPixels(data), data->Width * data->BytesPerPixel);
        ImTextureData_SetStatus(data, ImTextureStatus.ImTextureStatus_OK);
    }

    private struct RendererState
    {
        public SDL_Texture* Target;
        public int LogicalWidth;
        public int LogicalHeight;
        public SDL_RendererLogicalPresentation LogicalPresentation;
        public Vector2 Scale;
        public bool IsViewportSet;
        public SDL_Rect Viewport;
        public bool IsClipped;
        public SDL_Rect Clip;
    }
}
