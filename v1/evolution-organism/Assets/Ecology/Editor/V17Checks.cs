using System;
using System.IO;
namespace Ecology.Editor
{
    public static class V17Checks
    {
        public static void BuildValidated(){Rules();DemoTools.Build();}
        public static void Rules()
        {
            Directory.CreateDirectory("Validation/development-v17");Directory.CreateDirectory("Validation/performance-v16");
            NavigationCapacityChecks.Rules();RealismChecks.Rules();TravelChecks.Rules();SocialSignalChecks.BatchRules();
            OptimizationChecks.Rules();ForageBudgetChecks.Rules();MemoryOptimizationChecks.Rules();FlightChecks.Rules();FlightChecks.PassiveIntegration();
            File.WriteAllText("Validation/development-v17/regression.json","{\"passed\":true,\"navigationAndCapacity\":true,\"physiologyAndEnergy\":true,\"travelLearning\":true,\"socialSignals\":true,\"contactConstraints\":true,\"forageBudget\":true,\"memoryOptimizations\":true,\"wingPolarAndPassiveEnergy\":true}");
        }
    }
}
