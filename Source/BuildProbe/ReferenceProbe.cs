using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF.BuildProbe
{
    // Compile-only test: no patches, no game state changes.
    public static class ReferenceProbe
    {
        public static Type[] ReferencedTypes()
        {
            return new[] { typeof(Pawn), typeof(PawnKindDef), typeof(Vector3), typeof(Harmony) };
        }
    }
}
