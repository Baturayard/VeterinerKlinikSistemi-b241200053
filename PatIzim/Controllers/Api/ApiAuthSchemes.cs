using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace PatIzim.Controllers.Api;

public static class ApiAuthSchemes
{
    public const string BearerOrCookie = JwtBearerDefaults.AuthenticationScheme + ",Identity.Application";
} //401