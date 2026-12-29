using UnityEngine;

namespace H3raldry;

/// <summary>Where things are on screen, worked out here: asking the engine costs a slow call per object.</summary>
internal readonly struct Viewpoint
{
    private readonly Matrix4x4 _m;

    public Viewpoint(Camera camera) => _m = camera.projectionMatrix * camera.worldToCameraMatrix;

    /// <summary>Whether a position is on screen or at most the given shares of the screen outside it, and how far away.</summary>
    public bool Sees(Vector3 p, float side, float below, float above, out float depth)
    {
        depth = _m.m30 * p.x + _m.m31 * p.y + _m.m32 * p.z + _m.m33;
        if (depth <= 0f) return false;
        var x = ((_m.m00 * p.x + _m.m01 * p.y + _m.m02 * p.z + _m.m03) / depth + 1f) / 2f;
        var y = ((_m.m10 * p.x + _m.m11 * p.y + _m.m12 * p.z + _m.m13) / depth + 1f) / 2f;
        return x > -side && x < 1f + side && y > -below && y < 1f + above;
    }
}
