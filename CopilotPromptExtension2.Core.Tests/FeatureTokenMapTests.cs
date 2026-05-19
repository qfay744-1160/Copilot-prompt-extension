using CopilotPromptExtension2.Core;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class FeatureTokenMapTests
    {
        [Fact]
        public void Apply_ReplacesFullFeatureNameAndPaymentShortName()
        {
            var map = FeatureTokenMap.Create("APayment", "DPayment");

            var result = map.Apply("APayment APay aPay apay a pay CanAPay api/apay IAPayService APaySessionData");

            Assert.Equal("DPayment DPay dPay dpay d pay CanDPay api/dpay IDPayService DPaySessionData", result);
        }
    }
}
