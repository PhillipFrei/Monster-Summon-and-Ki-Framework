MSKF.FootprintMath.SelfTest();
System.Console.WriteLine("Footprint geometry: 16/16 checks passed.");

CreatureLifeTests.Run();
DevMenuTests.Run();
FootprintPathTests.Run();
RumpfTests.Run();

HitRayTests.Run();
MeleeReachTests.Run();
ProjectileHitTests.Run();
AreaHitTests.Run();
if (args.Length != 2) throw new System.ArgumentException("Pass reference Assembly-CSharp.dll and Test Creatures Defs directory.");
MeleeApiCheck.Run(args[0]);
GolemAnatomyTests.Run(args[1]);
RumpfPackageTests.Run(args[1]);
PartAbilityTests.Run(args[1]);
ProtectionTests.Run(args[1]);
SuppressionTests.Run(args[1]);

ActiveTests.Run();
AbilityIntegrationTests.Run(args[1]);
ActivePackage.Check(args[1]);
var optionalVef=System.Environment.GetEnvironmentVariable("MSKF_VEF_REF");
if(!string.IsNullOrEmpty(optionalVef))MeleeApiCheck.CheckVef(optionalVef);
IntegratedScenarios.Run();
StabilityTests.Run();
