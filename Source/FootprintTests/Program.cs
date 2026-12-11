MSKF.FootprintMath.SelfTest();
System.Console.WriteLine("Footprint geometry: 16/16 checks passed.");

FootprintPathTests.Run();

HitRayTests.Run();
MeleeReachTests.Run();
ProjectileHitTests.Run();
if (args.Length != 1) throw new System.ArgumentException("Pass the RimWorld reference Assembly-CSharp.dll to verify the melee hook.");
MeleeApiCheck.Run(args[0]);
