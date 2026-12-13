using Xunit;

namespace KSPCopilot.Math.Tests
{
    public class PhysicsConstantsTests
    {
        [Fact]
        public void KpaToAtmospheres_StandardSeaLevel_ReturnsOne()
        {
            double atm = PhysicsConstants.KpaToAtmospheres(PhysicsConstants.StandardAtmosphereKpa);
            Assert.Equal(1.0, atm, precision: 6);
        }

        [Fact]
        public void KpaToAtmospheres_ZeroOrNegative_ReturnsZero()
        {
            Assert.Equal(0.0, PhysicsConstants.KpaToAtmospheres(0.0));
            Assert.Equal(0.0, PhysicsConstants.KpaToAtmospheres(-5.0));
        }
    }
}

