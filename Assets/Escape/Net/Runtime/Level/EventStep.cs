using System;
using System.Collections;
using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 事件编排里的一步：等 Wait 秒（从上一步算起），再对 Target 做 Action。
    /// 用在 GameEvent 的"开始时 / 完成后"步骤和 StepTrigger 里，两台电脑各自执行同样的步骤。
    /// </summary>
    [Serializable]
    public class EventStep
    {
        public enum Kind
        {
            OpenDoor = 0,   // Target：RoomDoor
            CloseDoor = 1,  // Target：RoomDoor
            Show = 2,       // Target：任意物体，启用
            Hide = 3,       // Target：任意物体，禁用
            Fire = 4,       // Target：LevelTrigger（字幕卡、任务更新、完成事件、步骤触发器……）
        }

        [Tooltip("执行前等待的秒数（从上一步算起）")]
        public float wait;
        public Kind action;
        public GameObject target;

        /// <summary>
        /// 为 true 时表示正在"快进"：从后面的事件开始，前面事件的步骤被一次性补上。
        /// 这时不等待、门直接到位，Fire 类步骤（字幕卡等）跳过。
        /// </summary>
        public static bool FastForwarding { get; private set; }

        /// <summary>依次执行一串步骤。</summary>
        public static IEnumerator Run(EventStep[] steps)
        {
            if (steps == null) yield break;
            foreach (var step in steps)
            {
                if (step == null) continue;
                if (step.wait > 0f) yield return new WaitForSeconds(step.wait);
                step.Execute();
            }
        }

        /// <summary>快进：立即补上一串步骤的结果。</summary>
        public static void RunInstant(EventStep[] steps)
        {
            if (steps == null) return;
            FastForwarding = true;
            try
            {
                foreach (var step in steps)
                    if (step != null) step.Execute();
            }
            finally
            {
                FastForwarding = false;
            }
        }

        void Execute()
        {
            if (target == null) return;
            switch (action)
            {
                case Kind.OpenDoor:
                case Kind.CloseDoor:
                    var door = target.GetComponent<RoomDoor>();
                    if (door != null) door.SetOpen(action == Kind.OpenDoor, FastForwarding);
                    break;
                case Kind.Show:
                    target.SetActive(true);
                    break;
                case Kind.Hide:
                    target.SetActive(false);
                    break;
                case Kind.Fire:
                    if (FastForwarding) break;
                    var trigger = target.GetComponent<LevelTrigger>();
                    if (trigger != null) trigger.Fire();
                    break;
            }
        }
    }
}
