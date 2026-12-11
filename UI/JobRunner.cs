using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AutoMapper.UI
{
    /// <summary>
    /// Watches one background task per frame and runs its completion callback on Unity's main thread.
    /// Lives on the editor canvas (destroyed with the scene); if the scene closes first, the result is discarded.
    /// Public because Unity instantiates MonoBehaviours by type.
    /// </summary>
    public sealed class JobRunner : MonoBehaviour
    {
        internal Action<float> OnProgress;

        private Task task;
        private Func<float> progress;
        private Action completed;

        internal void Watch(Task work, Func<float> progressReader, Action onCompleted)
        {
            task = work;
            progress = progressReader;
            completed = onCompleted;
        }

        private void Update()
        {
            if (task == null) return;
            if (!task.IsCompleted)
            {
                if (progress != null) OnProgress?.Invoke(progress());
                return;
            }

            var callback = completed;
            task = null;
            progress = null;
            completed = null;
            callback?.Invoke();
        }
    }
}
