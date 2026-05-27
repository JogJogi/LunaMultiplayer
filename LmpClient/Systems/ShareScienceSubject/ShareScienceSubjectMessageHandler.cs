using LmpClient.Base;
using LmpClient.Base.Interface;
using LmpClient.Extensions;
using LmpCommon.Message.Data.ShareProgress;
using LmpCommon.Message.Interface;
using LmpCommon.Message.Types;
using System;
using System.Collections.Generic;

namespace LmpClient.Systems.ShareScienceSubject
{
    public class ShareScienceSubjectMessageHandler : SubSystem<ShareScienceSubjectSystem>, IMessageHandler
    {
        public System.Collections.Concurrent.ConcurrentQueue<IServerMessageBase> IncomingMessages { get; set; } = new System.Collections.Concurrent.ConcurrentQueue<IServerMessageBase>();

        public void HandleMessage(IServerMessageBase msg)
        {
            if (!(msg.Data is ShareProgressBaseMsgData msgData)) return;

            switch (msgData.ShareProgressMessageType)
            {
                case ShareProgressMessageType.ScienceSubjectUpdate:
                    if (msgData is ShareProgressScienceSubjectMsgData updateData)
                    {
                        var copy = new ScienceSubjectInfo(updateData.ScienceSubject);
                        System.QueueAction(() => ApplyScienceSubjectUpdate(copy));
                    }
                    break;

                case ShareProgressMessageType.ScienceSubjectRevert:
                    if (msgData is ShareProgressScienceSubjectRevertMsgData revertData)
                    {
                        var copies = new ScienceSubjectInfo[revertData.SubjectCount];
                        for (var i = 0; i < revertData.SubjectCount; i++)
                            copies[i] = new ScienceSubjectInfo(revertData.Subjects[i]);
                        System.QueueAction(() => ApplyScienceSubjectRevert(copies));
                    }
                    break;
            }
        }

        private static void ApplyScienceSubjectUpdate(ScienceSubjectInfo info)
        {
            System.StartIgnoringEvents();
            var currentSubjects = System.ScienceSubjects;

            if (info.IsDelta)
                ApplyDelta(currentSubjects, info);
            else
                ApplyFull(currentSubjects, info);

            System.StopIgnoringEvents();
        }

        private static void ApplyDelta(Dictionary<string, ScienceSubject> subjects, ScienceSubjectInfo delta)
        {
            if (!subjects.TryGetValue(delta.Id, out var existing))
            {
                LunaLog.LogWarning($"Received delta for unknown subject '{delta.Id}' — ignored (not yet discovered locally)");
                return;
            }

            existing.science = delta.Science;
            existing.scienceCap = delta.ScienceCap;
            existing.dataScale = delta.DataScale;
            existing.scientificValue = delta.ScientificValue;
            existing.subjectValue = delta.SubjectValue;
        }

        private static void ApplyFull(Dictionary<string, ScienceSubject> subjects, ScienceSubjectInfo info)
        {
            var received = ConvertToScienceSubject(info.Data, info.NumBytes);
            if (received == null) return;

            if (!subjects.TryGetValue(info.Id, out var existing))
            {
                subjects.Add(received.id, received);
            }
            else
            {
                existing.science = received.science;
                existing.scienceCap = received.scienceCap;
                existing.dataScale = received.dataScale;
                existing.scientificValue = received.scientificValue;
                existing.subjectValue = received.subjectValue;
            }
        }

        private static void ApplyScienceSubjectRevert(ScienceSubjectInfo[] snapshot)
        {
            System.StartIgnoringEvents();
            var currentSubjects = System.ScienceSubjects;

            foreach (var info in snapshot)
            {
                if (info == null) continue;
                if (!currentSubjects.TryGetValue(info.Id, out var existing)) continue;

                existing.science = info.Science;
                existing.scienceCap = info.ScienceCap;
                existing.dataScale = info.DataScale;
                existing.scientificValue = info.ScientificValue;
                existing.subjectValue = info.SubjectValue;
            }

            System.StopIgnoringEvents();
        }

        private static ScienceSubject ConvertToScienceSubject(byte[] data, int numBytes)
        {
            var node = new ConfigNode("Science");
            try
            {
                node.AddData(data.DeserializeToConfigNode(numBytes));
            }
            catch (Exception e)
            {
                LunaLog.LogError($"[LMP]: Error while deserializing science subject configNode: {e}");
                return null;
            }
            return new ScienceSubject(node);
        }
    }
}
