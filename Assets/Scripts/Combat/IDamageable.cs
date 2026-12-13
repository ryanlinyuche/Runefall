using UnityEngine;

public interface IDamageable
{
    bool TakeHit(int damage, Vector3 point);

    int Health { get; }
    int MaxHealth { get; }

    bool Heal(int amount);
}
