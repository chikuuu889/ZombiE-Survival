using UnityEngine;

namespace LastStand
{
    public sealed class CharacterPose : MonoBehaviour
    {
        [SerializeField] Transform[] legs;
        [SerializeField] Transform[] arms;
        [SerializeField] Transform body;
        [SerializeField] bool zombie;

        float motion;
        float phase;
        float swing;
        float deathAt = -1;
        bool attack;

        public void Configure(Transform[] legPivots, Transform[] armPivots, Transform root, bool enemy)
        {
            legs = legPivots;
            arms = armPivots;
            body = root;
            zombie = enemy;
        }

        public void SetMotion(float amount, bool attacking)
        {
            motion = Mathf.Clamp01(amount);
            attack = attacking;
        }

        public void BeginDeath() => deathAt = Time.time;

        public void ResetPose()
        {
            deathAt = -1;
            phase = 0;
            motion = 0;
            body.localRotation = Quaternion.identity;
        }

        void LateUpdate()
        {
            if (deathAt >= 0)
            {
                float fall = Mathf.SmoothStep(0, 1, (Time.time - deathAt) / .55f);
                body.localRotation = Quaternion.Euler(-fall * 88, 0, fall * 8);
                return;
            }

            phase += Time.deltaTime * Mathf.Lerp(2.7f, zombie ? 9 : 12, motion);
            swing = Mathf.MoveTowards(swing, attack ? 1 : 0, Time.deltaTime * 9);
            float stride = Mathf.Sin(phase) * motion;
            body.localPosition = new Vector3(0, Mathf.Abs(stride) * .055f, 0);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1;
                legs[i].localRotation = Quaternion.Euler(side * stride * 34, 0, side * (zombie ? 5 : 0));
                float arm = zombie ? -58 - swing * 34 - side * stride * 12 : -72 + side * stride * 4;
                arms[i].localRotation = Quaternion.Euler(arm, 0, side * (zombie ? 9 : 12));
            }
        }
    }
}
