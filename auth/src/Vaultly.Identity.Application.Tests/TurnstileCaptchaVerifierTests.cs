using System.Net;

using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Identity.Infrastructure.Captcha;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TurnstileCaptchaVerifierTests
{
    private const string Endpoint = "https://captcha.test/siteverify";

    [Test]
    public async Task Verify_SendsTheSecretTokenAndAddressAndAcceptsASuccess()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "success": true, "error-codes": [] }""");

        var solved = await Verifier(handler).VerifyAsync("token", "203.0.113.7", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(solved, Is.True);
            Assert.That(handler.RequestUri, Is.EqualTo(new Uri(Endpoint)));
            Assert.That(handler.Body, Is.EqualTo("secret=secret-key&response=token&remoteip=203.0.113.7"));
        });
    }

    [TestCase(HttpStatusCode.OK, """{ "success": false, "error-codes": ["timeout-or-duplicate"] }""")]
    [TestCase(HttpStatusCode.InternalServerError, "")]
    [TestCase(HttpStatusCode.OK, "not json")]
    public async Task Verify_RefusesWhateverIsNotASuccess(HttpStatusCode status, string body)
        => Assert.That(await Verifier(new StubHandler(status, body)).VerifyAsync("token", null, CancellationToken.None), Is.False);

    [Test]
    public async Task Verify_RefusesWhenTheServiceIsUnreachable()
        => Assert.That(await Verifier(new StubHandler(new HttpRequestException("down"))).VerifyAsync("token", null, CancellationToken.None), Is.False);

    [TestCase(null)]
    [TestCase(" ")]
    public async Task Verify_RefusesAMissingTokenWithoutACall(string? token)
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "success": true }""");

        var solved = await Verifier(handler).VerifyAsync(token, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(solved, Is.False);
            Assert.That(handler.RequestUri, Is.Null);
        });
    }

    [Test]
    public async Task Verify_RefusesAnOverlongTokenWithoutACall()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "success": true }""");

        await Verifier(handler).VerifyAsync(new string('a', TurnstileCaptchaVerifier.MaxTokenLength + 1), null, CancellationToken.None);

        Assert.That(handler.RequestUri, Is.Null);
    }

    private static TurnstileCaptchaVerifier Verifier(StubHandler handler)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(new HttpClient(handler));
        var options = Microsoft.Extensions.Options.Options.Create(new CaptchaOptions { SiteKey = "site-key", SecretKey = "secret-key", VerifyEndpoint = Endpoint });
        return new TurnstileCaptchaVerifier(factory.Object, options, new LoggerConfiguration().CreateLogger());
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;

        public StubHandler(HttpStatusCode status, string body)
            => _respond = () => new HttpResponseMessage(status) { Content = new StringContent(body) };

        public StubHandler(Exception failure) => _respond = () => throw failure;

        public Uri? RequestUri { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return _respond();
        }
    }
}
