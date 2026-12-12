using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;

namespace SilentBlade.Enemies
{
    // Per-instance visual state. World anchors survive interpolated render frames.
    internal struct EnemyLocomotionGait
    {
        private struct Foot
        {
            public bool Planted;
            public float WorldX, SwingBias;
        }

        private struct FootFrame
        {
            public Vector2 Target, Knee;
            public float Angle;
        }

        private Foot _front, _back;
        private float _direction;
        private int _facing;
        private float _speed, _distance, _length, _contact, _lastPhase;
        public float Phase { get; private set; }
        public float Run { get; private set; }
        public float Weight { get; private set; }
        public float Travel => _distance;
        public float Speed => _speed;
        public float Direction => _direction;
        public bool FrontSupport => _front.Planted;
        public bool BackSupport => _back.Planted;

        public void Sample(EnemyLocomotionSettings settings, float signedDelta, float seconds, int facing)
        {
            if (settings == null || !settings.enabled)
            {
                this = default;
                return;
            }
            if (seconds <= 0) return;
            _speed = Mathf.Abs(signedDelta) / seconds;
            float direction = Mathf.Sign(signedDelta);
            bool moving = _speed > .015f;
            if (_facing != facing || (moving && _direction != direction))
            {
                _front = _back = default;
                if (_facing != 0) Weight *= .55f;
            }
            _facing = facing;
            if (moving) _direction = direction;

            float fraction = Mathf.InverseLerp(settings.walkSpeed,
                Mathf.Max(settings.runSpeed, settings.walkSpeed + .15f), _speed);
            float run = moving && direction > 0 ? Mathf.SmoothStep(0, 1, fraction) : 0;
            Run = Mathf.MoveTowards(Run, run, seconds * 5.6f);
            float walk = Mathf.Max(.25f, settings.walkCycleDistance) * (_direction < 0 ? .81f : 1f);
            _length = Mathf.Lerp(walk, Mathf.Max(walk, settings.runCycleDistance), Run);
            _contact = Mathf.Lerp(Mathf.Clamp(settings.walkContact, .52f, .70f), .51f, Run);
            if (!moving) return;
            float travel = Mathf.Abs(signedDelta);
            Phase = Mathf.Repeat(Phase + travel / _length, 1);
            _distance += travel;
        }

        public void Blend(float dt, bool canMove)
        {
            float goal = _speed > .015f && canMove ? 1f : 0f;
            Weight = Mathf.MoveTowards(Weight, goal, dt * (goal > 0 ? 8f : 9f));
            if (Weight == 0) _front = _back = default;
        }

        public void Solve(ref Pose pose, EnemyVisualProfile profile, float rootX, float recoil)
        {
            if (Weight <= 0 || _length <= 0 || _facing == 0) return;
            var settings = profile.locomotion;
            float weight = Weight * (1 - recoil * .50f);
            float contact = Mathf.Cos(Phase * 4 * Mathf.PI);
            float balance = Mathf.Sin(Phase * 2 * Mathf.PI);
            pose.BodyAngle -= _direction * settings.runLean * Run * weight;
            pose.HeadAngle += _direction * settings.runLean * Run * weight * .52f;
            pose.BodyOffset.x += weight * (.022f * balance + .034f * Run * _direction);
            pose.BodyOffset.y -= weight * settings.contactDrop * (.5f + .5f * contact);
            pose.ArmFront += settings.armInertia * balance * weight;
            pose.Primary -= settings.armInertia * balance * weight * .72f;
            pose.ArmBack -= settings.armInertia * balance * weight * .58f;
            pose.Secondary += settings.armInertia * balance * weight * .38f;

            float tilt = (profile.body.restAngle + pose.BodyAngle) * Mathf.Deg2Rad;
            Vector2 hip = profile.body.offset + pose.BodyOffset;
            float lift = Mathf.Lerp(settings.walkLift * (_direction < 0 ? .82f : 1), settings.runLift, Run);
            // A backward step opens with the opposite leg while progress stays distance-driven.
            float frontPhase = _direction < 0 ? Mathf.Repeat(Phase + .5f, 1) : Phase;
            bool crossedFront = frontPhase < _lastPhase;
            float rearPhase = frontPhase < .5f ? frontPhase + .5f : frontPhase - .5f;
            bool crossedBack = _lastPhase < .5f && frontPhase >= .5f;
            var front = SampleFoot(ref _front, frontPhase, crossedFront, profile.shinFront, profile.frontSole, hip, tilt,
                rootX, weight, lift, pose.ShinFront, pose.LiftFront);
            var back = SampleFoot(ref _back, rearPhase, crossedBack, profile.shinBack, profile.backSole, hip, tilt,
                rootX, weight, lift, pose.ShinBack, pose.LiftBack);
            // Keep the opposing knee shapes when body tilt would otherwise bias both legs
            // in the same direction. Recompute the sole correction with the paired angles.
            if (front.Angle * back.Angle >= 0)
            {
                float paired = (front.Angle - back.Angle) * .5f;
                if (Mathf.Abs(paired) < .3f) paired = Mathf.Sign(balance * _direction) * .3f;
                front.Angle = paired;
                back.Angle = -paired;
            }
            pose.ShinFront = front.Angle;
            pose.ShinBack = back.Angle;
            pose.FrontLegOffset = CorrectSole(front, profile.shinFront, profile.frontSole, tilt, weight, settings.maxLegCorrection);
            pose.BackLegOffset = CorrectSole(back, profile.shinBack, profile.backSole, tilt, weight, settings.maxLegCorrection);
            _lastPhase = frontPhase;
        }

        private FootFrame SampleFoot(ref Foot foot, float phase, bool crossed, EnemyVisualProfile.Part leg, Vector3 sole,
            Vector2 hip, float tilt, float rootX, float weight, float lift, float angle, float originalLift)
        {
            // The shin sprite includes the foot. Articulate its existing knee joint
            // and use the heel/toe markers to place the sole, without scaling the art.
            bool support = phase < _contact;
            float u = support ? 0 : Mathf.Clamp01((phase - _contact) / (1 - _contact));
            float arc = Mathf.Sin(u * Mathf.PI);
            float excursion = _length * (_contact * .5f - phase);
            if (!support)
            {
                float tangent = -_length * (1 - _contact);
                excursion = _length * _contact * (u * u * (3 - 2 * u) - .5f) +
                    tangent * (u - 3 * u * u + 2 * u * u * u);
            }

            float center = (sole.x + sole.y) * .5f;
            float reference = NeutralFootX(leg, center, sole.z);
            float x = reference + excursion * _direction;
            if (support)
            {
                if (!foot.Planted || crossed) foot.WorldX = rootX + x * _facing;
                x += Mathf.Clamp((foot.WorldX - rootX) * _facing - x, -.12f, .12f);
                foot.SwingBias = 0;
            }
            else
            {
                if (foot.Planted) foot.SwingBias = Mathf.Clamp((foot.WorldX - rootX) * _facing - x, -.12f, .12f);
                x += foot.SwingBias * (1 - Mathf.SmoothStep(0, 1, u * 2));
            }
            foot.Planted = support;

            Vector2 knee = hip + Rotate(leg.offset + Vector2.up * originalLift, tilt);
            float shinLength = Mathf.Max(.1f, -sole.z);
            float reach = Mathf.Clamp((x - knee.x - center) / shinLength, -.62f, .62f);
            float pitch = Mathf.Asin(reach) * Mathf.Rad2Deg - tilt * Mathf.Rad2Deg - leg.restAngle;
            if (!support) pitch -= arc * (5 + 8 * Run) * _direction;
            angle = Mathf.Lerp(angle, pitch, weight * .73f);

            return new FootFrame { Knee = knee, Target = new Vector2(x, arc * arc * lift), Angle = angle };
        }

        private static Vector2 CorrectSole(FootFrame frame, EnemyVisualProfile.Part leg, Vector3 sole,
            float tilt, float weight, float limit)
        {
            float theta = (leg.restAngle + frame.Angle) * Mathf.Deg2Rad + tilt;
            float sin = Mathf.Sin(theta), cos = Mathf.Cos(theta);
            float center = (sole.x + sole.y) * .5f;
            Vector2 observed = frame.Knee + new Vector2(center * cos - sole.z * sin,
                Mathf.Min(sole.x * sin, sole.y * sin) + sole.z * cos);
            Vector2 requested = (frame.Target - observed) * weight;
            // Clamp each axis independently so excess horizontal reach does not lift the sole.
            limit = Mathf.Max(.05f, limit);
            var bounded = new Vector2(Mathf.Clamp(requested.x, -limit, limit), Mathf.Clamp(requested.y, -limit, limit));
            return Rotate(bounded, -tilt);
        }

        private static float NeutralFootX(EnemyVisualProfile.Part leg, float center, float soleY)
        {
            float radians = leg.restAngle * Mathf.Deg2Rad;
            return leg.offset.x * .78f + center * Mathf.Cos(radians) - soleY * Mathf.Sin(radians);
        }

        private static Vector2 Rotate(Vector2 value, float radians)
        {
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
        }
    }
}