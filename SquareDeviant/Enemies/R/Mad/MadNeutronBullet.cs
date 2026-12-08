using UnityEngine;

namespace SquareWar
{
    public class MadNeutronBullet : BulletBase
    {
        private GameObject _neutronBulletPrefab;
        private EnemyStatus _sourceStatus;

        public void InitializeNeutron(GameObject neutronPrefab, EnemyStatus srcStatus)
        {
            _neutronBulletPrefab = neutronPrefab;
            _sourceStatus = srcStatus;
        }

        protected override void OnTriggerEnter2D(Collider2D other)
        {
            var atom = other.GetComponent<MadAtomBullet>();
            if (atom != null)
            {
                atom.Explode();
                Deactivate();
                return;
            }

            base.OnTriggerEnter2D(other);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _neutronBulletPrefab = null;
            _sourceStatus = null;
        }
    }
}
