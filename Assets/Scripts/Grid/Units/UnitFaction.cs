
using UnityEngine;

public class UnitFaction : MonoBehaviour
{
    public enum Faction
    {
        Player,
        Enemy
    }

    [Header("Unit Team")]
    [SerializeField] private Faction faction;

    public Faction Team => faction;

    public bool IsEnemy(UnitFaction other)
    {
        if (other == null)
            return false;

        return faction != other.faction;
    }
}
