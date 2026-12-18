using Unity.Collections;
using UnityEngine;

namespace Thoughtss
{
    internal enum Reaction
    {
        Neutral,
        Smile,
        Surprise,
        Anger,
        Sadness,
        Fear,
        Disgust
    }

    internal sealed class FaceReactions
    {
        public const int Forehead = 10;
        private const float WarmupTime = 0.30f;
        private const float CalibrationTime = 0.85f;
        private const float HoldTime = 0.24f;

        private struct Features
        {
            public float MouthOpening, MouthWidth, MouthCorners;
            public float BrowHeight, BrowDistance, EyeOpening, NoseToLip;
            public float CornerDifference, BrowMiddle, UpperLip;

            public void AddSample(Features sample, float weight)
            {
                MouthOpening = Mathf.Lerp(MouthOpening, sample.MouthOpening, weight);
                MouthWidth = Mathf.Lerp(MouthWidth, sample.MouthWidth, weight);
                MouthCorners = Mathf.Lerp(MouthCorners, sample.MouthCorners, weight);
                BrowHeight = Mathf.Lerp(BrowHeight, sample.BrowHeight, weight);
                BrowDistance = Mathf.Lerp(BrowDistance, sample.BrowDistance, weight);
                EyeOpening = Mathf.Lerp(EyeOpening, sample.EyeOpening, weight);
                NoseToLip = Mathf.Lerp(NoseToLip, sample.NoseToLip, weight);
                CornerDifference = Mathf.Lerp(CornerDifference, sample.CornerDifference, weight);
                BrowMiddle = Mathf.Lerp(BrowMiddle, sample.BrowMiddle, weight);
                UpperLip = Mathf.Lerp(UpperLip, sample.UpperLip, weight);
            }

            private static float Smooth(float previous, float sample, float weight)
            {
                float change = Mathf.Abs(sample - previous);
                float fast = Mathf.Clamp01((change - .009f) / .008f);
                return Mathf.Lerp(previous, sample, Mathf.Lerp(weight, 1f, fast));
            }

            public void Stabilize(Features sample, float weight)
            {
                MouthOpening = Smooth(MouthOpening, sample.MouthOpening, weight);
                MouthWidth = Smooth(MouthWidth, sample.MouthWidth, weight);
                MouthCorners = Smooth(MouthCorners, sample.MouthCorners, weight);
                BrowHeight = Smooth(BrowHeight, sample.BrowHeight, weight);
                BrowDistance = Smooth(BrowDistance, sample.BrowDistance, weight);
                EyeOpening = Smooth(EyeOpening, sample.EyeOpening, weight);
                NoseToLip = Smooth(NoseToLip, sample.NoseToLip, weight);
                CornerDifference = Smooth(CornerDifference, sample.CornerDifference, weight);
                BrowMiddle = Smooth(BrowMiddle, sample.BrowMiddle, weight);
                UpperLip = Smooth(UpperLip, sample.UpperLip, weight);
            }
        }

        private float calibration;
        private Features baseline;
        private Features filtered;
        private float pitchTrend, restPitch, settling;
        private bool havePitch;
        private int samples;
        private readonly float[] evidence = new float[(int)Reaction.Disgust + 1];
        private float timeWithoutMatch;
        private int tiltDirection;
        private bool jawOpen;

        public bool Ready => calibration >= CalibrationTime;
        public bool ActiveTilt => tiltDirection != 0;
        public Reaction Current { get; private set; }

        public void Reset()
        {
            calibration = 0;
            baseline = default;
            filtered = default;
            havePitch = false;
            pitchTrend = restPitch = settling = 0f;
            samples = 0;
            Current = Reaction.Neutral;
            timeWithoutMatch = 0f;
            tiltDirection = 0;
            jawOpen = false;
            ClearEvidence();
        }

        public void Observe(NativeArray<Vector3> mesh, float elapsed, float tiltSlope = 0f, float pitch = 0f)
        {
            if (!mesh.IsCreated || mesh.Length != 468 || !(elapsed > 0f))
                return;

            float eyeWidth = Vector3.Distance(mesh[33], mesh[263]);
            if (!(eyeWidth >= 0.001f))
                return;

            Vector3 across = (mesh[263] - mesh[33]) / eyeWidth;
            Vector3 up = mesh[Forehead] - mesh[168];
            up = up - across * Vector3.Dot(up, across);
            float length = up.magnitude;
            if (!(length > .2f * eyeWidth))
                return;
            up = up / length;

            if (!Steady(pitch, elapsed))
                return;

            var features = new Features
            {
                MouthOpening = Vector3.Distance(mesh[13], mesh[14]) / eyeWidth,
                MouthWidth = Vector3.Distance(mesh[61], mesh[291]) / eyeWidth,
                MouthCorners = (Vector3.Dot(mesh[61], up) + Vector3.Dot(mesh[291], up) - Vector3.Dot(mesh[13], up) - Vector3.Dot(mesh[14], up)) / (2 * eyeWidth),
                BrowHeight = (Vector3.Dot(mesh[107], up) + Vector3.Dot(mesh[336], up) - Vector3.Dot(mesh[133], up) - Vector3.Dot(mesh[362], up)) / (2 * eyeWidth),
                BrowDistance = Vector3.Distance(mesh[107], mesh[336]) / eyeWidth,
                EyeOpening = (Vector3.Distance(mesh[159], mesh[145]) +
                    Vector3.Distance(mesh[386], mesh[374])) / (2 * eyeWidth),
                NoseToLip = (Vector3.Dot(mesh[2], up) - Vector3.Dot(mesh[0], up)) / eyeWidth,
                CornerDifference = (Vector3.Dot(mesh[61], up) - Vector3.Dot(mesh[291], up)) / eyeWidth,
                BrowMiddle = (Vector3.Dot(mesh[105], up) + Vector3.Dot(mesh[334], up) - Vector3.Dot(mesh[33], up) - Vector3.Dot(mesh[263], up)) / (2 * eyeWidth),
                UpperLip = (2 * Vector3.Dot(mesh[0], up) - Vector3.Dot(mesh[133], up) - Vector3.Dot(mesh[362], up)) / (2 * eyeWidth)
            };

            if (!Ready)
            {
                calibration += elapsed;
                if (calibration > WarmupTime)
                {
                    float average = 1f / ++samples;
                    float recent = elapsed / (.18f + elapsed);
                    float weight = average > recent ? average : recent;
                    baseline.AddSample(features, weight);
                    restPitch = Mathf.Lerp(restPitch, pitch, weight);
                    filtered.AddSample(baseline, 1f);
                }
                return;
            }

            filtered.Stabilize(features, elapsed / (.055f + elapsed));
            float uncertainty = Mathf.Min(.005f, Mathf.Abs(pitchTrend - restPitch) * .035f);

            int previousDirection = tiltDirection;
            float limit = tiltDirection == 0 ? .25f : .19f;
            tiltDirection = tiltSlope < -limit ? -1 : tiltSlope > limit ? 1 : 0;
            if (previousDirection != tiltDirection)
                ClearEvidence();

            float opening = filtered.MouthOpening - baseline.MouthOpening;
            jawOpen = opening > (jawOpen ? .040f : .065f);
            Reaction observed = tiltDirection < 0 ? (jawOpen ? Reaction.Fear : Reaction.Sadness)
                : tiltDirection > 0 ? (jawOpen ? Reaction.Disgust : Reaction.Anger)
                : Classify(filtered, uncertainty);
            Confirm(observed, elapsed);

            if (Current == Reaction.Neutral && observed == Reaction.Neutral &&
                tiltDirection == 0 && Mathf.Abs(pitchTrend - restPitch) < .080f &&
                evidence[(int)Reaction.Anger] == 0f &&
                evidence[(int)Reaction.Disgust] == 0f &&
                Mathf.Abs(opening) < .024f &&
                filtered.BrowHeight - baseline.BrowHeight < .010f &&
                filtered.BrowMiddle - baseline.BrowMiddle < .012f &&
                filtered.BrowDistance - baseline.BrowDistance < .008f &&
                Mathf.Abs(filtered.EyeOpening - baseline.EyeOpening) < .018f &&
                Classify(features, uncertainty) == Reaction.Neutral)
            {
                float weight = elapsed / (.85f + elapsed);
                baseline.BrowHeight = Mathf.Lerp(baseline.BrowHeight, filtered.BrowHeight, weight);
                baseline.BrowMiddle = Mathf.Lerp(baseline.BrowMiddle, filtered.BrowMiddle, weight);
                baseline.BrowDistance = Mathf.Lerp(baseline.BrowDistance, filtered.BrowDistance, weight);
                if (Mathf.Abs(filtered.MouthWidth - baseline.MouthWidth) < .024f &&
                    Mathf.Abs(filtered.MouthCorners - baseline.MouthCorners) < .012f)
                {
                    baseline.UpperLip = Mathf.Lerp(baseline.UpperLip, filtered.UpperLip, weight);
                    baseline.NoseToLip = Mathf.Lerp(baseline.NoseToLip, filtered.NoseToLip, weight);
                    baseline.CornerDifference = Mathf.Lerp(baseline.CornerDifference, filtered.CornerDifference, weight);
                }
            }
        }

        private bool Steady(float pitch, float elapsed)
        {
            if (!(pitch >= -1.001f && pitch <= 1.001f))
                return false;

            if (!havePitch)
            {
                pitchTrend = pitch;
                havePitch = true;
            }

            float deviation = Mathf.Abs(pitch - pitchTrend);
            pitchTrend = Mathf.Lerp(pitchTrend, pitch, elapsed / (.090f + elapsed));
            if (deviation > .037f)
            {
                settling = .085f;
                ClearEvidence();
                timeWithoutMatch = 0f;
            }
            else if (settling > 0f)
                settling -= elapsed;

            return settling <= 0f;
        }

        private void ClearEvidence()
        {
            for (int i = 0; i < evidence.Length; i++)
                evidence[i] = 0f;
        }

        private void Confirm(Reaction observed, float elapsed)
        {
            for (int i = 0; i < evidence.Length; i++)
            {
                if (i == (int)observed && observed != Current)
                    evidence[i] += elapsed;
                else
                    evidence[i] = evidence[i] > elapsed ? evidence[i] - elapsed : 0f;
            }

            bool expressive = Current == Reaction.Anger || Current == Reaction.Disgust;
            if (!expressive)
                timeWithoutMatch = 0f;
            else if (observed != Current)
                timeWithoutMatch += elapsed;
            else
                timeWithoutMatch = timeWithoutMatch > elapsed ? timeWithoutMatch - elapsed : 0f;

            if (evidence[(int)observed] >= HoldTime)
            {
                Current = observed;
                timeWithoutMatch = 0f;
                ClearEvidence();
            }
            else if (expressive &&
                (evidence[(int)Reaction.Neutral] >= .15f || timeWithoutMatch >= .30f))
            {
                Current = Reaction.Neutral;
                timeWithoutMatch = 0f;
                ClearEvidence();
            }
        }

        private Reaction Classify(Features features, float uncertainty)
        {
            float open = features.MouthOpening - baseline.MouthOpening;
            float wide = features.MouthWidth - baseline.MouthWidth;
            float corners = features.MouthCorners - baseline.MouthCorners;
            float brow = features.BrowHeight - baseline.BrowHeight;
            float browDistance = features.BrowDistance - baseline.BrowDistance;
            float eyes = features.EyeOpening - baseline.EyeOpening;
            float lipLift = baseline.NoseToLip - features.NoseToLip;

            float middle = features.BrowMiddle - baseline.BrowMiddle;
            float upper = features.UpperLip - baseline.UpperLip;
            float skew = Mathf.Abs(features.CornerDifference - baseline.CornerDifference);

            bool squint = eyes < -.006f && eyes > -.055f;
            bool raised = brow > .010f || middle > .011f || eyes > .006f;
            bool stretched = wide > Threshold(Reaction.Smile, .035f);
            bool raisedCorners = corners > Threshold(Reaction.Smile, .025f);

            if (raisedCorners && stretched && skew < .032f)
                return Reaction.Smile;

            bool tenseMouth = wide > .014f && corners < .017f;
            if (!squint && open > Threshold(Reaction.Fear, .031f) &&
                ((open < .098f && (tenseMouth || (raised && corners < .021f))) ||
                 (tenseMouth && raised)))
                return Reaction.Fear;

            if (open < .12f && corners < .022f)
            {
                bool drawnTogether = browDistance < -(.008f + uncertainty);
                bool narrowedEyes = eyes < -.011f && eyes > -.045f;
                bool innerDown = brow < -(.011f + uncertainty);
                bool middleDown = middle < -(.014f + uncertainty) && brow < .004f;
                bool coordinated = brow < -(.0085f + uncertainty) && middle < -(.006f + uncertainty)
                    && browDistance < -(.006f + uncertainty);
                bool pinch = drawnTogether && (innerDown || middleDown);
                if (pinch || coordinated)
                    return Reaction.Anger;

                bool lifted = lipLift > .014f + uncertainty && upper > .011f + uncertainty;
                bool twisted = skew > .027f && wide < .045f;
                bool parted = open > .026f;
                bool strongCurl = lipLift > .022f && upper > .018f;
                bool scowl = narrowedEyes && (innerDown || (middleDown && brow < -.006f));
                if (scowl && !(strongCurl || (lifted && twisted)))
                    return Reaction.Anger;

                bool curl = lifted && (narrowedEyes || parted || twisted);
                bool crooked = twisted && (parted || (narrowedEyes && upper > .010f));
                bool grimace = narrowedEyes && open > .045f && wide > .018f;
                if ((curl || crooked || grimace) && brow < .015f)
                    return Reaction.Disgust;

                bool clenched = narrowedEyes && wide > .035f && open < .025f && corners < .007f;
                if (clenched)
                    return Reaction.Anger;
            }

            if (open > Threshold(Reaction.Surprise, .105f) && wide < .12f)
                return Reaction.Surprise;

            if (open < .075f && brow > -.020f)
            {
                bool down = corners < -Threshold(Reaction.Sadness, .011f);
                bool pout = wide < -Threshold(Reaction.Sadness, .025f) && corners < .012f;
                if (down || pout)
                    return Reaction.Sadness;
            }

            if (raisedCorners || (stretched && corners >= -.01f && brow > -.024f))
                return Reaction.Smile;

            return Reaction.Neutral;
        }

        private float Threshold(Reaction reaction, float enter)
        {
            if (Current == reaction)
                return enter * .72f;

            return evidence[(int)reaction] > 0 ? enter * .85f : enter;
        }
    }
}
