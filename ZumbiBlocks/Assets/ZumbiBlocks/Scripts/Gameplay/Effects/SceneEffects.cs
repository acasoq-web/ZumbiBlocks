using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Base of the systems that stay loaded between scenes but show things that belong to one scene. Whatever they still show
    /// goes away together with that scene.
    /// </summary>
    public abstract class SceneEffects : MonoBehaviour
    {
        protected virtual void OnEnable() => SceneManager.sceneUnloaded += OnSceneUnloaded;

        protected virtual void OnDisable() => SceneManager.sceneUnloaded -= OnSceneUnloaded;

        void OnSceneUnloaded(Scene scene) => Clear();

        /// <summary>Removes everything that is still on show.</summary>
        protected abstract void Clear();
    }
}
