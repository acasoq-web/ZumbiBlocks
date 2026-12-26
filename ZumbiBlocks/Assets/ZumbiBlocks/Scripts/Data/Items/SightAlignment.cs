using System;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>
    /// Brings the line of sight of a weapon to the middle of the view. Both values use the axes of the face and belong to
    /// one arm clip, so the movement of the clip itself stays visible.
    /// </summary>
    [Serializable]
    public struct SightAlignment
    {
        [Tooltip("Turn of both arms around the head.")]
        public Quaternion armTurn;
        [Tooltip("Movement of the eyes in metres.")]
        public Vector2 eyeShift;

        public static SightAlignment None => new() { armTurn = Quaternion.identity };
    }
}
