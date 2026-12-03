using System;
using System.Collections.Generic;
using UnityEngine;

namespace Escape.Net
{
    [Serializable]
    public class LevelEntry
    {
        [Tooltip("关卡唯一标识，代码里用它判断当前是哪一关")]
        public string id = "level";

        [Tooltip("显示用名称")]
        public string displayName = "Level";

        [Tooltip("关卡场景名（必须加入 Build Profiles 的场景列表）")]
        public string sceneName = "";

        [Tooltip("本关主机（创建房间的玩家）担任的角色，加入方自动担任另一个")]
        public PlayerRole hostRole = PlayerRole.A;

        [Tooltip("本关是否允许说话（只用于界面提示）")]
        public bool talkAllowed = false;
    }

    /// <summary>整局的关卡顺序和联网相关参数。两台电脑使用同一份配置。</summary>
    [CreateAssetMenu(menuName = "Escape/Game Flow Config", fileName = "GameFlowConfig")]
    public class GameFlowConfig : ScriptableObject
    {
        public List<LevelEntry> levels = new List<LevelEntry>();

        [Header("出口确认")]
        [Tooltip("两人按下出口按钮的时间差在此范围内（秒）才算同时")]
        public float exitSyncWindow = 0.5f;

        [Tooltip("一人按下后，等待对方按下的额外宽限（秒），用来抵消网络延迟")]
        public float exitPressGrace = 0.3f;

        [Tooltip("门打开后多久进入下一关（秒）")]
        public float exitToNextLevelDelay = 1.0f;

        [Header("失败")]
        [Tooltip("失败后多久重开当前关（秒），之后可以给奶蛙演出留时间")]
        public float failRestartDelay = 1.0f;

        [Tooltip("有人死亡时，死亡字幕卡（\"你死了\" / \"B 死了\"）停留的秒数，播完后重开")]
        public float deathCardSeconds = 2.5f;

        [Header("调试")]
        [Tooltip("从第几关开始（0 = 第一关），用于测试")]
        public int startLevelIndex = 0;

        [Tooltip("起始关卡从第几个事件开始（0 = 第一个事件），用于测试")]
        public int startEventIndex = 0;
    }
}
