using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Api.Common.Attributes;
using Umbraco.Cms.Api.Common.Filters;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Web.Common.Routing;
using UmbConstants = Umbraco.Cms.Core.Constants;

namespace Our.Umbraco.MailQueue.Controllers;

/// <summary>Shared routing, authorization and serialization for every Mail Queue endpoint.</summary>
/// <remarks>
///     <para>
///         <b>Administrators only, without exception.</b> Emails contain personal data, and those for a
///         password reset or an invitation contain a link that logs somebody in. Do not add an action
///         with a weaker policy, and never <c>[AllowAnonymous]</c>. <c>AuthorizationTests</c> discovers
///         every action by itself and fails on both.
///     </para>
///     <para>
///         A state-changing action is a <c>PUT</c> or a <c>DELETE</c>, never a <c>POST</c>. Umbraco 19
///         authenticates with a cookie and has no antiforgery token, so on a site that sets
///         <c>AuthCookieSameSite</c> to <c>None</c> another website can post here. A browser does not send
///         a cross-site PUT or DELETE without asking this site's CORS policy first.
///     </para>
///     <para>
///         No action may declare a 401 or 403 <c>ProducesResponseType</c>. Umbraco adds both itself, and a
///         second one throws while the OpenAPI document is generated.
///     </para>
/// </remarks>
[ApiController]
[BackOfficeRoute("mailqueue/api/v{version:apiVersion}")]
[Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
[MapToApi(Constants.ApiName)]
[JsonOptionsName(UmbConstants.JsonOptionsNames.BackOffice)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class MailQueueApiControllerBase : ControllerBase
{
}
