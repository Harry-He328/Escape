using NUnit.Framework;

namespace Escape.Net.Tests
{
    public class ExitSyncJudgeTests
    {
        ExitSyncJudge Make() => new ExitSyncJudge(0.5, 0.3);

        [Test]
        public void SinglePress_IsPending()
        {
            Assert.AreEqual(ExitSyncJudge.Result.Pending, Make().Register(PlayerRole.A, 10.0));
        }

        [Test]
        public void BothWithinWindow_Matches()
        {
            var j = Make();
            j.Register(PlayerRole.A, 10.0);
            Assert.AreEqual(ExitSyncJudge.Result.Matched, j.Register(PlayerRole.B, 10.45));
        }

        [Test]
        public void BOrderFirst_AlsoMatches()
        {
            var j = Make();
            j.Register(PlayerRole.B, 10.0);
            Assert.AreEqual(ExitSyncJudge.Result.Matched, j.Register(PlayerRole.A, 9.6));
        }

        [Test]
        public void BothOutsideWindow_MissedAndCleared()
        {
            var j = Make();
            j.Register(PlayerRole.A, 10.0);
            Assert.AreEqual(ExitSyncJudge.Result.Missed, j.Register(PlayerRole.B, 10.6));
            Assert.IsFalse(j.HasPress(PlayerRole.A));
            Assert.IsFalse(j.HasPress(PlayerRole.B));
        }

        [Test]
        public void SamePlayerPressingTwice_DoesNotMatchItself()
        {
            var j = Make();
            j.Register(PlayerRole.A, 10.0);
            Assert.AreEqual(ExitSyncJudge.Result.Pending, j.Register(PlayerRole.A, 10.1));
        }

        [Test]
        public void LonePress_ExpiresAfterWindowPlusGrace()
        {
            var j = Make();
            j.Register(PlayerRole.A, 10.0);
            Assert.IsFalse(j.Expire(10.7));
            Assert.IsTrue(j.HasPress(PlayerRole.A));
            Assert.IsTrue(j.Expire(10.81));
            Assert.IsFalse(j.HasPress(PlayerRole.A));
        }

        [Test]
        public void AfterExpire_NewPairCanMatch()
        {
            var j = Make();
            j.Register(PlayerRole.A, 10.0);
            j.Expire(11.0);
            j.Register(PlayerRole.B, 11.0);
            Assert.AreEqual(ExitSyncJudge.Result.Matched, j.Register(PlayerRole.A, 11.2));
        }
    }
}
