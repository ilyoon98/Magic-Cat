using System.Collections.Generic;
using UnityEngine;

// Resources holds the references so the player and Editor use the same authored effects.
internal sealed class CombatFxPalette : ScriptableObject
{
    public GameObject hit;
    public GameObject critical;
    public GameObject explosion;
    public GameObject heal;
    public GameObject fire;
    public GameObject water;
    public GameObject earth;
    public GameObject wood;
    public GameObject trap;
    public GameObject arcane;
    public GameObject ritual;
    public GameObject transformation;

    internal IEnumerable<GameObject> Prefabs
    {
        get
        {
            yield return hit;
            yield return critical;
            yield return explosion;
            yield return heal;
            yield return fire;
            yield return water;
            yield return earth;
            yield return wood;
            yield return trap;
            yield return arcane;
            yield return ritual;
            yield return transformation;
        }
    }
}
