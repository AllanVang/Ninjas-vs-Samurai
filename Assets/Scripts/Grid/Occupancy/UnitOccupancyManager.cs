
using System.Collections.Generic;
using UnityEngine;

public class UnitOccupancyManager : MonoBehaviour
{
    private Dictionary<Vector3Int, GameObject> occupiedCells =
        new Dictionary<Vector3Int, GameObject>();

    private Dictionary<Vector3Int, GameObject> reservedCells =
        new Dictionary<Vector3Int, GameObject>();

    private Dictionary<Vector3Int, GameObject> attackPositions =
        new Dictionary<Vector3Int, GameObject>();

    public bool RegisterUnit(GameObject unit, Vector3Int cell)
    {
        if (unit == null)
            return false;

        CleanDestroyedUnits();

        if (IsOccupied(cell, unit) || IsReserved(cell, unit))
            return false;

        occupiedCells[cell] = unit;
        return true;
    }

    public void UnregisterUnit(GameObject unit, Vector3Int cell)
    {
        if (occupiedCells.TryGetValue(cell, out GameObject occupant)
            && occupant == unit)
        {
            occupiedCells.Remove(cell);
        }

        ReleaseAllReservations(unit);
    }

    public bool IsOccupied(Vector3Int cell, GameObject requestingUnit = null)
    {
        CleanDestroyedUnits();

        return occupiedCells.TryGetValue(cell, out GameObject occupant)
               && occupant != requestingUnit;
    }

    public bool IsReserved(Vector3Int cell, GameObject requestingUnit = null)
    {
        CleanDestroyedUnits();

        return reservedCells.TryGetValue(cell, out GameObject reserver)
               && reserver != requestingUnit;
    }

    public bool ReserveCell(GameObject unit, Vector3Int cell)
    {
        if (unit == null || IsOccupied(cell, unit) ||
            IsReserved(cell, unit))
            return false;

        reservedCells[cell] = unit;
        return true;
    }

    public void ReleaseReservation(GameObject unit, Vector3Int cell)
    {
        if (reservedCells.TryGetValue(cell, out GameObject reserver)
            && reserver == unit)
        {
            reservedCells.Remove(cell);
        }
    }

    public bool ReserveAttackPosition(GameObject unit, Vector3Int cell)
    {
        if (unit == null || IsOccupied(cell, unit))
            return false;

        if (attackPositions.TryGetValue(cell, out GameObject reserver)
            && reserver != unit)
            return false;

        attackPositions[cell] = unit;
        return true;
    }

    public void ReleaseAttackPosition(GameObject unit, Vector3Int cell)
    {
        if (attackPositions.TryGetValue(cell, out GameObject reserver)
            && reserver == unit)
        {
            attackPositions.Remove(cell);
        }
    }

    public bool IsAttackPositionReserved(
        Vector3Int cell,
        GameObject requestingUnit = null)
    {
        CleanDestroyedUnits();

        return attackPositions.TryGetValue(cell, out GameObject reserver)
               && reserver != requestingUnit;
    }

    public void ReleaseAllReservations(GameObject unit)
    {
        if (unit == null)
            return;

        RemoveUnitReservations(reservedCells, unit);
        RemoveUnitReservations(attackPositions, unit);
    }

    private void RemoveUnitReservations(
        Dictionary<Vector3Int, GameObject> dictionary,
        GameObject unit)
    {
        List<Vector3Int> cells = new List<Vector3Int>();

        foreach (var entry in dictionary)
        {
            if (entry.Value == unit)
                cells.Add(entry.Key);
        }

        foreach (Vector3Int cell in cells)
            dictionary.Remove(cell);
    }

    public bool MoveUnit(GameObject unit, Vector3Int oldCell, Vector3Int newCell)
    {
        if (unit == null || IsOccupied(newCell, unit))
            return false;

        if (!reservedCells.TryGetValue(newCell, out GameObject reserver)
            || reserver != unit)
            return false;

        if (!occupiedCells.TryGetValue(oldCell, out GameObject occupant)
            || occupant != unit)
            return false;

        occupiedCells.Remove(oldCell);
        reservedCells.Remove(newCell);
        occupiedCells[newCell] = unit;

        return true;
    }

    public GameObject GetOccupant(Vector3Int cell)
    {
        occupiedCells.TryGetValue(cell, out GameObject occupant);
        return occupant;
    }

    private void CleanDestroyedUnits()
    {
        CleanDictionary(occupiedCells);
        CleanDictionary(reservedCells);
        CleanDictionary(attackPositions);
    }

    private void CleanDictionary(
        Dictionary<Vector3Int, GameObject> dictionary)
    {
        List<Vector3Int> cells = new List<Vector3Int>();

        foreach (var entry in dictionary)
        {
            if (entry.Value == null)
                cells.Add(entry.Key);
        }

        foreach (Vector3Int cell in cells)
            dictionary.Remove(cell);
    }
}
