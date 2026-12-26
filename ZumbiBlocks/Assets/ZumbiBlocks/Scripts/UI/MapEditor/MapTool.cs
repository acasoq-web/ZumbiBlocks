using UnityEngine;

namespace ZumbiBlocks.UI
{
    /// <summary>Where the mouse is and which keys change its meaning.</summary>
    readonly struct MouseState
    {
        /// <summary>Position in pixels from the lower left corner of the screen.</summary>
        public readonly Vector2 position;
        public readonly Ray ray;
        /// <summary>The click adds to the selection.</summary>
        public readonly bool adds;

        public MouseState(Vector2 position, Ray ray, bool adds) => (this.position, this.ray, this.adds) = (position, ray, adds);
    }

    /// <summary>What the left button of the mouse does in the scene.</summary>
    abstract class MapTool
    {
        protected const float DragDistance = 5;

        protected MapWorkspace Workspace { get; }

        protected MapTool(MapWorkspace workspace) => Workspace = workspace;

        /// <summary>Text key of the help at the bottom of the screen.</summary>
        public abstract string Hint { get; }

        public virtual void Hover(MouseState mouse) { }
        public virtual void Press(MouseState mouse) { }
        public virtual void Drag(MouseState mouse) { }
        public virtual void Release(MouseState mouse) { }
        /// <summary>Forgets a movement that was not finished. Returns false when there was none.</summary>
        public virtual bool Cancel() => false;
        /// <summary>The mouse went to a window of the editor.</summary>
        public virtual void Leave() { }
        /// <summary>Uses the wheel. Returns false when the camera may use it.</summary>
        public virtual bool Wheel(int steps) => false;
        public virtual void Draw(EditorMarks marks) { }
        /// <summary>Another tool takes the place of this one.</summary>
        public virtual void Close() { }
    }
}
