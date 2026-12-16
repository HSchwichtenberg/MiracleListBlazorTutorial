using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Web;

public class MLAuthSchemeHandler : AuthenticationHandler<MLAuthSchemeOptions>
{
 public MLAuthSchemeHandler(
     IOptionsMonitor<MLAuthSchemeOptions> options,
     ILoggerFactory logger,
     UrlEncoder encoder, IHttpContextAccessor httpContextAccessor) : base(options, logger, encoder)
 {

 }

 protected async override Task<AuthenticateResult> HandleAuthenticateAsync()
 {
  return AuthenticateResult.Fail("Authentifizierung nur in Blazor Server");
 }
}

public class MLAuthSchemeOptions : AuthenticationSchemeOptions
{
}

