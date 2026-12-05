using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesShapeSequence
    {
        public TribesShapeSequence(
            int nameIndex,
            int cyclic,
            float duration,
            int priority,
            int firstFrameTriggerIndex,
            int frameTriggerCount,
            int iflSubSequenceCount,
            int firstIflSubSequenceIndex)
        {
            NameIndex = nameIndex;
            Cyclic = cyclic;
            Duration = duration;
            Priority = priority;
            FirstFrameTriggerIndex = firstFrameTriggerIndex;
            FrameTriggerCount = frameTriggerCount;
            IflSubSequenceCount = iflSubSequenceCount;
            FirstIflSubSequenceIndex = firstIflSubSequenceIndex;
        }

        public int NameIndex { get; }
        public int Cyclic { get; }
        public float Duration { get; }
        public int Priority { get; }
        public int FirstFrameTriggerIndex { get; }
        public int FrameTriggerCount { get; }
        public int IflSubSequenceCount { get; }
        public int FirstIflSubSequenceIndex { get; }
    }

    public struct TribesShapeSubSequence
    {
        public TribesShapeSubSequence(
            int sequenceIndex, int keyframeCount, int firstKeyframeIndex)
        {
            SequenceIndex = sequenceIndex;
            KeyframeCount = keyframeCount;
            FirstKeyframeIndex = firstKeyframeIndex;
        }

        public int SequenceIndex { get; }
        public int KeyframeCount { get; }
        public int FirstKeyframeIndex { get; }
    }

    public struct TribesShapeKeyframe
    {
        public TribesShapeKeyframe(
            float position, uint rawTransformIndex, uint rawMaterialIndex)
        {
            Position = position;
            RawTransformIndex = rawTransformIndex;
            RawMaterialIndex = rawMaterialIndex;
        }

        public float Position { get; }
        public uint RawTransformIndex { get; }
        public uint RawMaterialIndex { get; }
    }

    public struct TribesShapeTransition
    {
        public TribesShapeTransition(
            int startSequenceIndex,
            int endSequenceIndex,
            float startPosition,
            float endPosition,
            float duration,
            TribesQuaternion16 rotation,
            TribesFloat3 translation,
            bool hasScale,
            TribesFloat3 scale)
        {
            StartSequenceIndex = startSequenceIndex;
            EndSequenceIndex = endSequenceIndex;
            StartPosition = startPosition;
            EndPosition = endPosition;
            Duration = duration;
            Rotation = rotation;
            Translation = translation;
            HasScale = hasScale;
            Scale = scale;
        }

        public int StartSequenceIndex { get; }
        public int EndSequenceIndex { get; }
        public float StartPosition { get; }
        public float EndPosition { get; }
        public float Duration { get; }
        public TribesQuaternion16 Rotation { get; }
        public TribesFloat3 Translation { get; }
        public bool HasScale { get; }
        public TribesFloat3 Scale { get; }
    }

    public struct TribesShapeFrameTrigger
    {
        public TribesShapeFrameTrigger(float position, uint rawValue)
        {
            Position = position;
            RawValue = rawValue;
        }

        public float Position { get; }
        public uint RawValue { get; }
    }

    public enum TribesShapeTrackTargetKind
    {
        Node = 0,
        Object,
    }

    public sealed class TribesShapeTrackPlan
    {
        private readonly IReadOnlyList<TribesShapeKeyframe> _keyframes;

        internal TribesShapeTrackPlan(
            TribesShapeTrackTargetKind targetKind,
            int targetIndex,
            string targetName,
            int subSequenceIndex,
            TribesShapeSubSequence subSequence,
            IReadOnlyList<TribesShapeKeyframe> keyframes)
        {
            TargetKind = targetKind;
            TargetIndex = targetIndex;
            TargetName = targetName ?? string.Empty;
            SubSequenceIndex = subSequenceIndex;
            FirstKeyframeIndex = subSequence.FirstKeyframeIndex;
            KeyframeCount = subSequence.KeyframeCount;
            _keyframes = keyframes;
            FirstPosition = KeyframeCount == 0
                ? 0f
                : keyframes[FirstKeyframeIndex].Position;
            LastPosition = KeyframeCount == 0
                ? 0f
                : keyframes[checked(
                    FirstKeyframeIndex + KeyframeCount - 1)].Position;
        }

        public TribesShapeTrackTargetKind TargetKind { get; }
        public int TargetIndex { get; }
        public string TargetName { get; }
        public int SubSequenceIndex { get; }
        public int FirstKeyframeIndex { get; }
        public int KeyframeCount { get; }
        public float FirstPosition { get; }
        public float LastPosition { get; }

        // Plans reference the decoded shape's cloned, read-only keyframe storage.
        // A successful ordering/range check remains valid for this plan's lifetime.
        internal bool NormalizedPositionsValidated { get; set; }

        public TribesShapeKeyframe GetKeyframe(int ordinal)
        {
            if (ordinal < 0 || ordinal >= KeyframeCount)
                throw new ArgumentOutOfRangeException(nameof(ordinal));
            return _keyframes[checked(FirstKeyframeIndex + ordinal)];
        }

        // This track's keyframes as an array for the per-frame samplers (no interface calls).
        private TribesShapeKeyframe[] _keys;
        internal TribesShapeKeyframe[] Keys
        {
            get
            {
                if (_keys != null) return _keys;
                var keys = new TribesShapeKeyframe[KeyframeCount];
                for (int i = 0; i < keys.Length; i++) keys[i] = GetKeyframe(i);
                return _keys = keys;
            }
        }
    }

    public sealed class TribesShapeSequencePlan
    {
        internal TribesShapeSequencePlan(
            int sequenceIndex,
            string name,
            TribesShapeSequence sequence,
            TribesShapeTrackPlan[] tracks)
        {
            SequenceIndex = sequenceIndex;
            Name = name ?? string.Empty;
            Sequence = sequence;
            TrackArray = (TribesShapeTrackPlan[])tracks.Clone();
            Tracks = new ReadOnlyCollection<TribesShapeTrackPlan>(TrackArray);
        }

        internal TribesShapeTrackPlan[] TrackArray { get; }

        public int SequenceIndex { get; }
        public string Name { get; }
        public TribesShapeSequence Sequence { get; }
        public IReadOnlyList<TribesShapeTrackPlan> Tracks { get; }
    }

    public sealed class TribesShapeMaterialRemap
    {
        internal TribesShapeMaterialRemap(int[] materialIndices)
        {
            MaterialIndices = new ReadOnlyCollection<int>(
                (int[])materialIndices.Clone());
        }

        public IReadOnlyList<int> MaterialIndices { get; }
    }

    public sealed class TribesShapeFrameTriggerSample
    {
        internal TribesShapeFrameTriggerSample(uint[] rawValues)
        {
            RawValues = new ReadOnlyCollection<uint>(
                (uint[])rawValues.Clone());
        }

        public IReadOnlyList<uint> RawValues { get; }
    }

    public struct TribesShapeSequencePositionSample
    {
        public TribesShapeSequencePositionSample(
            float normalizedPosition, int repeatCount)
        {
            NormalizedPosition = normalizedPosition;
            RepeatCount = repeatCount;
        }

        public float NormalizedPosition { get; }
        public int RepeatCount { get; }
    }

    public static class TribesShapeSequencePositionNormalizer
    {
        public static bool TryNormalize(
            TribesShape shape,
            int sequenceIndex,
            float position,
            out TribesShapeSequencePositionSample sample,
            out TribesDiagnostic diagnostic)
        {
            sample = default(TribesShapeSequencePositionSample);
            if (shape == null)
                return Fail(string.Empty, "shapeSequencePosition",
                    "decoded shape", "missing", out diagnostic);
            if (sequenceIndex < 0 ||
                sequenceIndex >= shape.Sequences.Count)
                return Fail(shape.LogicalPath,
                    "shapeSequencePosition.sequenceIndex",
                    "index within decoded sequences",
                    Number(sequenceIndex), out diagnostic);
            if (float.IsNaN(position) || float.IsInfinity(position))
                return Fail(shape.LogicalPath,
                    "shapeSequencePosition.position",
                    "finite sequence position",
                    position.ToString("R", CultureInfo.InvariantCulture),
                    out diagnostic);

            TribesShapeSequence sequence = shape.Sequences[sequenceIndex];
            int repeatCount = 0;
            float normalizedPosition = position;
            if (position < 0f || position > 1f)
            {
                if (sequence.Cyclic == 0)
                {
                    normalizedPosition = position < 0f ? 0f : 1f;
                }
                else
                {
                    double whole = Math.Floor((double)position);
                    if (whole < int.MinValue || whole > int.MaxValue)
                        return Fail(shape.LogicalPath,
                            "shapeSequencePosition.repeatCount",
                            "floor within signed 32-bit range",
                            whole.ToString("R", CultureInfo.InvariantCulture),
                            out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    repeatCount = (int)whole;
                    normalizedPosition = (float)(position - whole);
                }
            }

            sample = new TribesShapeSequencePositionSample(
                normalizedPosition, repeatCount);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    public static class TribesShapeSequenceTimeAdvancer
    {
        public static bool TryAdvance(
            TribesShape shape,
            int sequenceIndex,
            float currentPosition,
            float deltaSeconds,
            float timeScale,
            out TribesShapeSequencePositionSample sample,
            out TribesDiagnostic diagnostic)
        {
            sample = default(TribesShapeSequencePositionSample);
            if (shape == null)
                return Fail(string.Empty, "shapeSequenceTime",
                    "decoded shape", "missing", out diagnostic);
            if (sequenceIndex < 0 ||
                sequenceIndex >= shape.Sequences.Count)
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.sequenceIndex",
                    "index within decoded sequences",
                    Number(sequenceIndex), out diagnostic);
            if (!Finite(currentPosition) ||
                currentPosition < 0f || currentPosition > 1f)
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.currentPosition",
                    "finite normalized position in [0,1]",
                    currentPosition.ToString(
                        "R", CultureInfo.InvariantCulture), out diagnostic);
            if (!Finite(deltaSeconds))
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.deltaSeconds",
                    "finite caller-supplied delta seconds",
                    deltaSeconds.ToString(
                        "R", CultureInfo.InvariantCulture), out diagnostic);
            if (!Finite(timeScale))
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.timeScale",
                    "finite caller-supplied time scale",
                    timeScale.ToString(
                        "R", CultureInfo.InvariantCulture), out diagnostic);

            TribesShapeSequence sequence = shape.Sequences[sequenceIndex];
            if (!Finite(sequence.Duration) || sequence.Duration <= 0f)
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.duration",
                    "positive finite sequence duration",
                    sequence.Duration.ToString(
                        "R", CultureInfo.InvariantCulture), out diagnostic);

            double position = currentPosition +
                (double)deltaSeconds / sequence.Duration * timeScale;
            if (double.IsNaN(position) || double.IsInfinity(position) ||
                position < -float.MaxValue || position > float.MaxValue)
                return Fail(shape.LogicalPath,
                    "shapeSequenceTime.position",
                    "finite single-precision sequence position",
                    position.ToString("R", CultureInfo.InvariantCulture),
                    out diagnostic);

            return TribesShapeSequencePositionNormalizer.TryNormalize(
                shape, sequenceIndex, (float)position,
                out sample, out diagnostic);
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic)
        {
            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.InvalidArgument,
                path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    public static class TribesShapeFrameTriggerSampler
    {
        private const int OutputBytesPerTrigger = 4;

        // Player::clientProcess asks for one cue, in authored trigger order.
        // Keep that bounded result without allocating a collection every frame.
        // The recovered native inner loop does not enforce its output bound;
        // deliberately return only the first crossing instead of reproducing it.
        public static bool TryGetFirst(
            TribesShape shape, int sequenceIndex, float previousPosition,
            float nextPosition, int repeatCount, bool bidirectional,
            out uint value)
        {
            value = 0;
            if (shape == null || sequenceIndex < 0 || sequenceIndex >= shape.Sequences.Count ||
                !Normalized(previousPosition) || !Normalized(nextPosition)) return false;
            TribesShapeSequence sequence = shape.Sequences[sequenceIndex];
            if (sequence.FirstFrameTriggerIndex < 0 || sequence.FrameTriggerCount < 0 ||
                (long)sequence.FirstFrameTriggerIndex + sequence.FrameTriggerCount > shape.FrameTriggers.Count)
                return false;
            bool forward = repeatCount > 0 || repeatCount == 0 && nextPosition > previousPosition;
            for (int ordinal = 0; ordinal < sequence.FrameTriggerCount; ordinal++)
            {
                TribesShapeFrameTrigger trigger = shape.FrameTriggers[sequence.FirstFrameTriggerIndex + ordinal];
                if (!Normalized(Math.Abs(trigger.Position))) return false;
                if (Crossed(trigger, previousPosition, nextPosition, repeatCount, bidirectional, forward))
                { value = trigger.RawValue; return true; }
            }
            return false;
        }

        private static bool Crossed(TribesShapeFrameTrigger trigger, float previousPosition,
            float nextPosition, int repeatCount, bool bidirectional, bool forward)
        {
            if (!bidirectional && forward != (trigger.Position >= 0f)) return false;
            float position = Math.Abs(trigger.Position);
            bool afterPrevious = position >= previousPosition;
            bool beforeNext = position < nextPosition;
            if (!forward) { afterPrevious = !afterPrevious; beforeNext = !beforeNext; }
            return repeatCount != 0 ? afterPrevious || beforeNext : afterPrevious && beforeNext;
        }

        public static bool TryCollect(
            TribesShape shape,
            int sequenceIndex,
            float previousPosition,
            float nextPosition,
            int repeatCount,
            bool bidirectional,
            out TribesShapeFrameTriggerSample sample,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            sample = null;
            limits = limits ?? TribesReadLimits.Default;
            if (shape == null)
                return Fail(string.Empty, "shapeFrameTriggers",
                    "decoded shape", "missing", out diagnostic);
            if (sequenceIndex < 0 ||
                sequenceIndex >= shape.Sequences.Count)
                return Fail(shape.LogicalPath,
                    "shapeFrameTriggers.sequenceIndex",
                    "index within decoded sequences",
                    Number(sequenceIndex), out diagnostic);
            if (!Normalized(previousPosition))
                return Fail(shape.LogicalPath,
                    "shapeFrameTriggers.previousPosition",
                    "finite value from zero through one",
                    Float(previousPosition), out diagnostic);
            if (!Normalized(nextPosition))
                return Fail(shape.LogicalPath,
                    "shapeFrameTriggers.nextPosition",
                    "finite value from zero through one",
                    Float(nextPosition), out diagnostic);

            TribesShapeSequence sequence = shape.Sequences[sequenceIndex];
            if (sequence.FrameTriggerCount > limits.MaximumCollectionCount)
                return Fail(shape.LogicalPath,
                    "shapeFrameTriggers.count",
                    "within configured collection limit",
                    Number(sequence.FrameTriggerCount), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            long outputBytes = checked(
                (long)sequence.FrameTriggerCount * OutputBytesPerTrigger);
            if (outputBytes > limits.MaximumInputBytes)
                return Fail(shape.LogicalPath,
                    "shapeFrameTriggers.outputBytes",
                    "within configured byte limit", Number(outputBytes),
                    out diagnostic, TribesDiagnosticCode.InputTooLarge);

            bool forward = repeatCount > 0 ||
                repeatCount == 0 && nextPosition > previousPosition;
            var values = new List<uint>(sequence.FrameTriggerCount);
            for (int ordinal = 0;
                ordinal < sequence.FrameTriggerCount; ordinal++)
            {
                TribesShapeFrameTrigger trigger = shape.FrameTriggers[checked(
                    sequence.FirstFrameTriggerIndex + ordinal)];
                float triggerPosition = Math.Abs(trigger.Position);
                if (!Normalized(triggerPosition))
                    return Fail(shape.LogicalPath,
                        "shapeFrameTriggers.triggerPosition",
                        "encoded magnitude from zero through one",
                        Float(trigger.Position), out diagnostic);
                if (Crossed(trigger, previousPosition, nextPosition, repeatCount, bidirectional, forward))
                    values.Add(trigger.RawValue);
            }

            sample = new TribesShapeFrameTriggerSample(values.ToArray());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool Normalized(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value) &&
            value >= 0f && value <= 1f;

        private static string Float(float value) =>
            value.ToString("R", CultureInfo.InvariantCulture);

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    public static class TribesShapeCelKeySelector
    {
        public static bool TrySelectOrdinal(
            TribesShape shape,
            int subSequenceIndex,
            float normalizedPosition,
            out int keyframeOrdinal,
            out TribesDiagnostic diagnostic)
        {
            keyframeOrdinal = -1;
            if (shape == null)
                return Fail(string.Empty, "shapeCelKey",
                    "decoded shape", "missing", out diagnostic);
            if (subSequenceIndex < 0 ||
                subSequenceIndex >= shape.SubSequences.Count)
                return Fail(shape.LogicalPath,
                    "shapeCelKey.subSequenceIndex",
                    "index within decoded subsequences",
                    Number(subSequenceIndex), out diagnostic);
            if (float.IsNaN(normalizedPosition) ||
                float.IsInfinity(normalizedPosition) ||
                normalizedPosition < 0f || normalizedPosition > 1f)
                return Fail(shape.LogicalPath,
                    "shapeCelKey.normalizedPosition",
                    "finite value from zero through one",
                    normalizedPosition.ToString("R",
                        CultureInfo.InvariantCulture), out diagnostic);

            TribesShapeSubSequence subSequence =
                shape.SubSequences[subSequenceIndex];
            if (subSequence.SequenceIndex < 0 ||
                subSequence.SequenceIndex >= shape.Sequences.Count)
                return Fail(shape.LogicalPath, "shapeCelKey.sequenceIndex",
                    "concrete sequence for cel selection",
                    Number(subSequence.SequenceIndex), out diagnostic);
            if (subSequence.KeyframeCount <= 0)
                return Fail(shape.LogicalPath, "shapeCelKey.keyframeCount",
                    "at least one keyframe", Number(subSequence.KeyframeCount),
                    out diagnostic);

            float previous = -1f;
            for (int ordinal = 0;
                ordinal < subSequence.KeyframeCount; ordinal++)
            {
                TribesShapeKeyframe keyframe = shape.Keyframes[checked(
                    subSequence.FirstKeyframeIndex + ordinal)];
                if (float.IsNaN(keyframe.Position) ||
                    float.IsInfinity(keyframe.Position) ||
                    keyframe.Position < 0f || keyframe.Position > 1f)
                    return Fail(shape.LogicalPath,
                        "shapeCelKey.keyPosition",
                        "finite value from zero through one",
                        keyframe.Position.ToString("R",
                            CultureInfo.InvariantCulture), out diagnostic);
                if (ordinal > 0 && keyframe.Position < previous)
                    return Fail(shape.LogicalPath,
                        "shapeCelKey.positionOrder",
                        "nondecreasing key positions",
                        Number(ordinal), out diagnostic);
                previous = keyframe.Position;
                if (keyframe.Position <= normalizedPosition)
                    keyframeOrdinal = ordinal;
            }

            if (keyframeOrdinal < 0)
                keyframeOrdinal = shape.Sequences[
                    subSequence.SequenceIndex].Cyclic != 0
                    ? subSequence.KeyframeCount - 1
                    : 0;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic)
        {
            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.InvalidArgument,
                path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    // Sequence grouping and endpoint exposure are adapted from the pinned MIT
    // open-siege/siege-studio renderer recorded in THIRD-PARTY-NOTICES.md.
    // Raw keyframe words remain inert; this is not a playback implementation.
    public static class TribesShapeSequencePlanBuilder
    {
        private const int OutputBytesPerSequence = 64;
        private const int OutputBytesPerTrack = 64;

        public static bool TryBuildAll(
            TribesShapePlan shapePlan,
            out TribesShapeSequencePlan[] plans,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            plans = null;
            limits = limits ?? TribesReadLimits.Default;
            if (shapePlan == null || shapePlan.Shape == null ||
                shapePlan.Detail == null)
                return Fail(string.Empty, "shapeSequencePlan",
                    "decoded shape detail plan", "missing",
                    out diagnostic);

            TribesShape shape = shapePlan.Shape;
            try
            {
                if (shape.Sequences.Count > limits.MaximumCollectionCount)
                    return Fail(shape.LogicalPath,
                        "shapeSequencePlan.sequenceCount",
                        "within configured collection limit",
                        Number(shape.Sequences.Count), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);

                long trackCount = CountTracks(shape, shapePlan.Detail);
                if (trackCount > limits.MaximumCollectionCount)
                    return Fail(shape.LogicalPath,
                        "shapeSequencePlan.trackCount",
                        "within configured collection limit",
                        Number(trackCount), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                long outputBytes = checked(
                    (long)shape.Sequences.Count * OutputBytesPerSequence +
                    trackCount * OutputBytesPerTrack);
                if (outputBytes > limits.MaximumInputBytes)
                    return Fail(shape.LogicalPath,
                        "shapeSequencePlan.outputBytes",
                        "within configured byte limit", Number(outputBytes),
                        out diagnostic, TribesDiagnosticCode.InputTooLarge);

                var tracks = new List<TribesShapeTrackPlan>[
                    shape.Sequences.Count];
                foreach (int nodeIndex in shapePlan.Detail.NodeIndices)
                {
                    TribesShapeNode node = shape.Nodes[nodeIndex];
                    AddTracks(shape, tracks,
                        TribesShapeTrackTargetKind.Node,
                        nodeIndex, Name(shape, node.NameIndex),
                        node.FirstSubSequenceIndex,
                        node.SubSequenceCount);
                }
                foreach (int objectIndex in shapePlan.Detail.ObjectIndices)
                {
                    TribesShapeObject value = shape.Objects[objectIndex];
                    AddTracks(shape, tracks,
                        TribesShapeTrackTargetKind.Object,
                        objectIndex, Name(shape, value.NameIndex),
                        value.FirstSubSequenceIndex,
                        value.SubSequenceCount);
                }

                plans = new TribesShapeSequencePlan[shape.Sequences.Count];
                for (int sequenceIndex = 0;
                    sequenceIndex < plans.Length; sequenceIndex++)
                {
                    TribesShapeSequence sequence =
                        shape.Sequences[sequenceIndex];
                    plans[sequenceIndex] = new TribesShapeSequencePlan(
                        sequenceIndex, Name(shape, sequence.NameIndex),
                        sequence, tracks[sequenceIndex]?.ToArray() ??
                            Array.Empty<TribesShapeTrackPlan>());
                }
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (OverflowException)
            {
                return Fail(shape.LogicalPath,
                    "shapeSequencePlan.outputBytes",
                    "checked bounded output size", "overflow",
                    out diagnostic, TribesDiagnosticCode.InputTooLarge);
            }
        }

        private static long CountTracks(
            TribesShape shape, TribesShapeDetailPlan detail)
        {
            long count = 0;
            foreach (int nodeIndex in detail.NodeIndices)
            {
                TribesShapeNode node = shape.Nodes[nodeIndex];
                count = checked(count + CountTracks(
                    shape, node.FirstSubSequenceIndex,
                    node.SubSequenceCount));
            }
            foreach (int objectIndex in detail.ObjectIndices)
            {
                TribesShapeObject value = shape.Objects[objectIndex];
                count = checked(count + CountTracks(
                    shape, value.FirstSubSequenceIndex,
                    value.SubSequenceCount));
            }
            return count;
        }

        private static int CountTracks(
            TribesShape shape, int firstSubSequenceIndex,
            int subSequenceCount)
        {
            int count = 0;
            for (int ordinal = 0; ordinal < subSequenceCount; ordinal++)
                if (shape.SubSequences[checked(
                        firstSubSequenceIndex + ordinal)].SequenceIndex >= 0)
                    count = checked(count + 1);
            return count;
        }

        private static void AddTracks(
            TribesShape shape,
            List<TribesShapeTrackPlan>[] tracks,
            TribesShapeTrackTargetKind targetKind,
            int targetIndex,
            string targetName,
            int firstSubSequenceIndex,
            int subSequenceCount)
        {
            for (int ordinal = 0; ordinal < subSequenceCount; ordinal++)
            {
                int subSequenceIndex = checked(
                    firstSubSequenceIndex + ordinal);
                TribesShapeSubSequence subSequence =
                    shape.SubSequences[subSequenceIndex];
                if (subSequence.SequenceIndex < 0)
                    continue;

                List<TribesShapeTrackPlan> sequenceTracks =
                    tracks[subSequence.SequenceIndex];
                if (sequenceTracks == null)
                {
                    sequenceTracks = new List<TribesShapeTrackPlan>();
                    tracks[subSequence.SequenceIndex] = sequenceTracks;
                }
                sequenceTracks.Add(new TribesShapeTrackPlan(
                    targetKind, targetIndex, targetName,
                    subSequenceIndex, subSequence, shape.Keyframes));
            }
        }

        private static string Name(TribesShape shape, int nameIndex) =>
            nameIndex < 0 ? string.Empty : shape.Names[nameIndex];

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    public static class TribesShapeIflRemapBuilder
    {
        private const uint V7MaterialIndexMask = 0x0fffffffu;
        private const uint V8MaterialIndexMask = 0x0fffu;
        private const int OutputBytesPerMaterial = 4;

        public static bool TryBuildKeyframeSample(
            TribesShape shape,
            int sequenceIndex,
            int keyframeOrdinal,
            out TribesShapeMaterialRemap remap,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            if (keyframeOrdinal < 0)
            {
                remap = null;
                return Fail(shape == null ? string.Empty : shape.LogicalPath,
                    "shapeIflRemap.keyframeOrdinal",
                    "nonnegative selected ordinal",
                    Number(keyframeOrdinal), out diagnostic);
            }
            return TryBuildSample(shape, sequenceIndex, keyframeOrdinal,
                0f, false, out remap, out diagnostic, limits);
        }

        public static bool TryBuildPositionSample(
            TribesShape shape,
            int sequenceIndex,
            float normalizedPosition,
            out TribesShapeMaterialRemap remap,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            if (float.IsNaN(normalizedPosition) ||
                float.IsInfinity(normalizedPosition) ||
                normalizedPosition < 0f || normalizedPosition > 1f)
            {
                remap = null;
                return Fail(shape == null ? string.Empty : shape.LogicalPath,
                    "shapeIflRemap.normalizedPosition",
                    "finite value from zero through one",
                    normalizedPosition.ToString("R",
                        CultureInfo.InvariantCulture), out diagnostic);
            }
            return TryBuildSample(shape, sequenceIndex, 0,
                normalizedPosition, true,
                out remap, out diagnostic, limits);
        }

        private static bool TryBuildSample(
            TribesShape shape,
            int sequenceIndex,
            int keyframeOrdinal,
            float normalizedPosition,
            bool selectByPosition,
            out TribesShapeMaterialRemap remap,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits)
        {
            remap = null;
            limits = limits ?? TribesReadLimits.Default;
            if (shape == null)
                return Fail(string.Empty, "shapeIflRemap",
                    "decoded shape", "missing", out diagnostic);
            if (sequenceIndex < 0 ||
                sequenceIndex >= shape.Sequences.Count)
                return Fail(shape.LogicalPath,
                    "shapeIflRemap.sequenceIndex",
                    "index within decoded sequences",
                    Number(sequenceIndex), out diagnostic);
            if (shape.DefaultMaterialCount < 0 ||
                shape.DefaultMaterialCount > limits.MaximumCollectionCount)
                return Fail(shape.LogicalPath,
                    "shapeIflRemap.materialCount",
                    "within configured collection limit",
                    Number(shape.DefaultMaterialCount), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            long outputBytes = checked(
                (long)shape.DefaultMaterialCount * OutputBytesPerMaterial);
            if (outputBytes > limits.MaximumInputBytes)
                return Fail(shape.LogicalPath,
                    "shapeIflRemap.outputBytes",
                    "within configured byte limit", Number(outputBytes),
                    out diagnostic, TribesDiagnosticCode.InputTooLarge);

            var materialIndices = new int[shape.DefaultMaterialCount];
            for (int index = 0; index < materialIndices.Length; index++)
                materialIndices[index] = index;
            TribesShapeSequence sequence = shape.Sequences[sequenceIndex];
            if (sequence.IflSubSequenceCount == 0 ||
                materialIndices.Length == 0)
            {
                remap = new TribesShapeMaterialRemap(materialIndices);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (shape.Materials == null)
                return Fail(shape.LogicalPath,
                    "shapeIflRemap.materials",
                    "decoded material list for active IFL tracks",
                    "missing", out diagnostic);

            uint materialIndexMask = shape.Version <= 7
                ? V7MaterialIndexMask
                : V8MaterialIndexMask;
            for (int ordinal = 0;
                ordinal < sequence.IflSubSequenceCount; ordinal++)
            {
                int subSequenceIndex = checked(
                    sequence.FirstIflSubSequenceIndex + ordinal);
                if (subSequenceIndex < 0 ||
                    subSequenceIndex >= shape.SubSequences.Count)
                    return Fail(shape.LogicalPath,
                        "shapeIflRemap.subSequence",
                        "active range within decoded subsequences",
                        Number(subSequenceIndex), out diagnostic);
                TribesShapeSubSequence subSequence =
                    shape.SubSequences[subSequenceIndex];
                int selectedOrdinal = keyframeOrdinal;
                if (selectByPosition)
                {
                    if (!TribesShapeCelKeySelector.TrySelectOrdinal(
                            shape, subSequenceIndex, normalizedPosition,
                            out selectedOrdinal, out diagnostic))
                        return false;
                }
                else if (selectedOrdinal >= subSequence.KeyframeCount)
                    return Fail(shape.LogicalPath,
                        "shapeIflRemap.keyframeOrdinal",
                        "ordinal within every selected IFL track",
                        Number(selectedOrdinal), out diagnostic);
                TribesShapeKeyframe keyframe = shape.Keyframes[checked(
                    subSequence.FirstKeyframeIndex + selectedOrdinal)];
                uint sourceIndex =
                    keyframe.RawMaterialIndex & materialIndexMask;
                if (sourceIndex >= materialIndices.Length)
                    return Fail(shape.LogicalPath,
                        "shapeIflRemap.sourceMaterial",
                        "index within default material remap",
                        sourceIndex.ToString(CultureInfo.InvariantCulture),
                        out diagnostic);
                if (keyframe.RawTransformIndex >=
                    shape.Materials.MaterialCount)
                    return Fail(shape.LogicalPath,
                        "shapeIflRemap.targetMaterial",
                        "index within decoded material detail",
                        keyframe.RawTransformIndex.ToString(
                            CultureInfo.InvariantCulture),
                        out diagnostic);
                materialIndices[(int)sourceIndex] =
                    (int)keyframe.RawTransformIndex;
            }

            remap = new TribesShapeMaterialRemap(materialIndices);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }

    internal static class TribesShapeAnimationDecoder
    {
        private const uint V7MaterialIndexMask = 0x0fffffffu;
        private const uint V8MaterialIndexLimit = 4096u;

        internal static TribesShapeSequence[] ReadSequences(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            int count)
        {
            const int recordBytes = 32;
            reader.Slice(offset, reader.CheckedByteCount(
                count, recordBytes, "shape.sequences"), "shape.sequences");
            var result = new TribesShapeSequence[count];
            for (int index = 0; index < result.Length; index++)
            {
                int record = checked(offset + index * recordBytes);
                result[index] = new TribesShapeSequence(
                    reader.ReadInt32LittleEndian(record, "sequence.name"),
                    reader.ReadInt32LittleEndian(checked(record + 4),
                        "sequence.cyclic"),
                    ReadFinite(snapshot, reader, checked(record + 8),
                        "sequence.duration"),
                    reader.ReadInt32LittleEndian(checked(record + 12),
                        "sequence.priority"),
                    reader.ReadInt32LittleEndian(checked(record + 16),
                        "sequence.firstFrameTrigger"),
                    reader.ReadInt32LittleEndian(checked(record + 20),
                        "sequence.frameTriggerCount"),
                    reader.ReadInt32LittleEndian(checked(record + 24),
                        "sequence.iflSubSequenceCount"),
                    reader.ReadInt32LittleEndian(checked(record + 28),
                        "sequence.firstIflSubSequence"));
            }
            offset = checked(offset + count * recordBytes);
            return result;
        }

        internal static TribesShapeSubSequence[] ReadSubSequences(
            TribesBoundedReader reader,
            ref int offset,
            int count,
            int version)
        {
            int recordBytes = version <= 7 ? 12 : 6;
            reader.Slice(offset, reader.CheckedByteCount(
                count, recordBytes, "shape.subSequences"),
                "shape.subSequences");
            var result = new TribesShapeSubSequence[count];
            for (int index = 0; index < result.Length; index++)
            {
                int record = checked(offset + index * recordBytes);
                result[index] = version <= 7
                    ? new TribesShapeSubSequence(
                        reader.ReadInt32LittleEndian(record,
                            "subSequence.sequence"),
                        reader.ReadInt32LittleEndian(checked(record + 4),
                            "subSequence.keyframeCount"),
                        reader.ReadInt32LittleEndian(checked(record + 8),
                            "subSequence.firstKeyframe"))
                    : new TribesShapeSubSequence(
                        reader.ReadInt16LittleEndian(record,
                            "subSequence.sequence"),
                        reader.ReadInt16LittleEndian(checked(record + 2),
                            "subSequence.keyframeCount"),
                        reader.ReadInt16LittleEndian(checked(record + 4),
                            "subSequence.firstKeyframe"));
            }
            offset = checked(offset + count * recordBytes);
            return result;
        }

        internal static TribesShapeKeyframe[] ReadKeyframes(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            int count,
            int version)
        {
            int recordBytes = version <= 7 ? 12 : 8;
            reader.Slice(offset, reader.CheckedByteCount(
                count, recordBytes, "shape.keyframes"), "shape.keyframes");
            var result = new TribesShapeKeyframe[count];
            for (int index = 0; index < result.Length; index++)
            {
                int record = checked(offset + index * recordBytes);
                uint transformIndex = version <= 7
                    ? reader.ReadUInt32LittleEndian(
                        checked(record + 4), "keyframe.transform")
                    : reader.ReadUInt16LittleEndian(
                        checked(record + 4), "keyframe.transform");
                uint materialIndex = version <= 7
                    ? reader.ReadUInt32LittleEndian(
                        checked(record + 8), "keyframe.material")
                    : reader.ReadUInt16LittleEndian(
                        checked(record + 6), "keyframe.material");
                if (version <= 7 && transformIndex >= ushort.MaxValue)
                    throw new TribesFormatException(new TribesDiagnostic(
                        TribesDiagnosticCode.CountOutOfRange,
                        snapshot.LogicalPath, checked(record + 4),
                        "keyframe.transform",
                        "v7 index below 65535",
                        transformIndex.ToString(
                            CultureInfo.InvariantCulture)));
                uint decodedMaterialIndex =
                    materialIndex & V7MaterialIndexMask;
                if (version <= 7 &&
                    decodedMaterialIndex >= V8MaterialIndexLimit)
                    throw new TribesFormatException(new TribesDiagnostic(
                        TribesDiagnosticCode.CountOutOfRange,
                        snapshot.LogicalPath, checked(record + 8),
                        "keyframe.material",
                        "v7 material index below 4096",
                        decodedMaterialIndex.ToString(
                            CultureInfo.InvariantCulture)));
                result[index] = new TribesShapeKeyframe(
                    ReadKeyframePosition(snapshot, reader, record),
                    transformIndex, materialIndex);
            }
            offset = checked(offset + count * recordBytes);
            return result;
        }

        internal static TribesShapeTransition[] ReadTransitions(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            int count,
            int version)
        {
            int recordBytes = version == 6 ? 60 : version == 7 ? 52 : 40;
            reader.Slice(offset, reader.CheckedByteCount(
                count, recordBytes, "shape.transitions"), "shape.transitions");
            var result = new TribesShapeTransition[count];
            for (int index = 0; index < result.Length; index++)
            {
                int record = checked(offset + index * recordBytes);
                TribesQuaternion16 rotation = version == 6
                    ? ReadQuaternionFloatAs16(snapshot, reader, checked(record + 20), "transition.rotation")
                    : ReadQuaternion16(reader, checked(record + 20), "transition.rotation");
                int tOff = version == 6 ? checked(record + 36) : checked(record + 28);
                TribesFloat3 translation = ReadFloat3(
                    snapshot, reader, tOff,
                    "transition.translation");
                TribesFloat3 scale = version <= 7
                    ? ReadFloat3(snapshot, reader, checked(tOff + 12),
                        "transition.scale")
                    : default(TribesFloat3);
                result[index] = new TribesShapeTransition(
                    reader.ReadInt32LittleEndian(record,
                        "transition.startSequence"),
                    reader.ReadInt32LittleEndian(checked(record + 4),
                        "transition.endSequence"),
                    ReadFinite(snapshot, reader, checked(record + 8),
                        "transition.startPosition"),
                    ReadFinite(snapshot, reader, checked(record + 12),
                        "transition.endPosition"),
                    ReadFinite(snapshot, reader, checked(record + 16),
                        "transition.duration"),
                    rotation, translation, version <= 7, scale);
            }
            offset = checked(offset + count * recordBytes);
            return result;
        }

        internal static TribesShapeFrameTrigger[] ReadFrameTriggers(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            int count)
        {
            const int recordBytes = 8;
            reader.Slice(offset, reader.CheckedByteCount(
                count, recordBytes, "shape.frameTriggers"),
                "shape.frameTriggers");
            var result = new TribesShapeFrameTrigger[count];
            for (int index = 0; index < result.Length; index++)
            {
                int record = checked(offset + index * recordBytes);
                result[index] = new TribesShapeFrameTrigger(
                    ReadFinite(snapshot, reader, record,
                        "frameTrigger.position"),
                    reader.ReadUInt32LittleEndian(checked(record + 4),
                        "frameTrigger.value"));
            }
            offset = checked(offset + count * recordBytes);
            return result;
        }

        private static TribesQuaternion16 ReadQuaternion16(
            TribesBoundedReader reader, int offset, string field) =>
            new TribesQuaternion16(
                reader.ReadInt16LittleEndian(offset, field + ".x"),
                reader.ReadInt16LittleEndian(checked(offset + 2), field + ".y"),
                reader.ReadInt16LittleEndian(checked(offset + 4), field + ".z"),
                reader.ReadInt16LittleEndian(checked(offset + 6), field + ".w"));

        private static TribesQuaternion16 ReadQuaternionFloatAs16(
            TribesInputSnapshot snapshot, TribesBoundedReader reader, int offset, string field)
        {
            static short Pack(float v) => (short)Math.Clamp((int)MathF.Round(v * 32767f), short.MinValue, short.MaxValue);
            return new TribesQuaternion16(
                Pack(ReadFinite(snapshot, reader, offset, field + ".x")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 4), field + ".y")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 8), field + ".z")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 12), field + ".w")));
        }

        private static TribesFloat3 ReadFloat3(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            string field) =>
            new TribesFloat3(
                ReadFinite(snapshot, reader, offset, field + ".x"),
                ReadFinite(snapshot, reader, checked(offset + 4), field + ".y"),
                ReadFinite(snapshot, reader, checked(offset + 8), field + ".z"));

        private static float ReadFinite(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            string field)
        {
            float value = reader.ReadSingleLittleEndian(offset, field);
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new TribesFormatException(new TribesDiagnostic(
                    TribesDiagnosticCode.MalformedHeader,
                    snapshot.LogicalPath, offset, field,
                    "finite single", "non-finite"));
            return value;
        }

        private static float ReadKeyframePosition(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset)
        {
            float value = reader.ReadSingleLittleEndian(
                offset, "keyframe.position");
            if (!float.IsNaN(value) && !float.IsInfinity(value) ||
                TribesEquipmentHudProfileV1
                    .AllowsRawNonFiniteKeyframe(snapshot))
                return value;
            throw new TribesFormatException(new TribesDiagnostic(
                TribesDiagnosticCode.MalformedHeader,
                snapshot.LogicalPath, offset, "keyframe.position",
                "finite single", "non-finite"));
        }
    }
}
