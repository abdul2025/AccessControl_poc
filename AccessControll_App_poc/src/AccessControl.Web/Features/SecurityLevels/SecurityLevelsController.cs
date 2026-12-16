using AccessControl.Application.Features.SecurityLevels;
using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Application.Features.SecurityLevels.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Authorization;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.SecurityLevels.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.SecurityLevels;

[Authorize(Policy = AuthorizationPolicies.LocationConfiguration)]
public sealed class SecurityLevelsController(ISecurityLevelService securityLevelService) : ModalFormController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var list = await securityLevelService.ListAsync(cancellationToken);
        return View(list.Value!);
    }

    [HttpGet]
    public IActionResult Create() => FormView(nameof(Create), new SecurityLevelFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(SecurityLevelFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Create), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await securityLevelService.CreateAsync(
            new CreateSecurityLevelDto(form.Code, form.Name, form.ReviewMonths, form.OwnerMustApprove, form.Description),
            cancellationToken);

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Create), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Security level created.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await securityLevelService.GetByIdAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var level = result.Value!;
        return FormView(nameof(Edit), new SecurityLevelFormViewModel
        {
            Code = level.Code,
            Name = level.Name,
            ReviewMonths = level.ReviewMonths,
            OwnerMustApprove = level.OwnerMustApprove,
            Description = level.Description,
            RowVersion = Convert.ToBase64String(level.RowVersion),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, SecurityLevelFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryDecodeRowVersion(form.RowVersion, out var rowVersion))
        {
            ModelState.AddModelError(string.Empty, SecurityLevelErrors.ConcurrencyConflictMessage);
        }

        if (!ModelState.IsValid)
        {
            return FormView(nameof(Edit), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await securityLevelService.UpdateAsync(
            id,
            new UpdateSecurityLevelDto(form.Code, form.Name, form.ReviewMonths, form.OwnerMustApprove, form.Description, rowVersion),
            cancellationToken);

        if (result.ErrorCode == SecurityLevelErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Edit), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Security level updated.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    /// <summary>Moves the level one step up or down the order.</summary>
    [HttpPost]
    public async Task<IActionResult> Move(Guid id, bool higher, CancellationToken cancellationToken)
    {
        var result = await securityLevelService.MoveAsync(id, higher, cancellationToken);
        if (result.IsFailure)
        {
            TempData[ErrorMessageKey] = result.ErrorMessage;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await securityLevelService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Delete), result.Value!) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        Result result = TryDecodeRowVersion(rowVersion, out var expectedRowVersion)
            ? await securityLevelService.DeleteAsync(id, expectedRowVersion, cancellationToken)
            : Result.Failure(SecurityLevelErrors.ConcurrencyConflict, SecurityLevelErrors.ConcurrencyConflictMessage);

        if (result.IsSuccess)
        {
            return Saved("Security level deleted.", Url.Action(nameof(Index))!);
        }

        // Re-render the confirmation with the current values and row version.
        var current = await securityLevelService.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        ModelState.AddModelError(string.Empty, result.ErrorMessage!);
        return FormView(nameof(Delete), current.Value!, StatusCodes.Status409Conflict);
    }

    private static int StatusFor(string errorCode) => errorCode == SecurityLevelErrors.Validation
        ? StatusCodes.Status422UnprocessableEntity
        : StatusCodes.Status409Conflict;

    /// <summary>Shows the error next to the field it is about, or in the form summary.</summary>
    private void AddError(string errorCode, string errorMessage)
    {
        var key = errorCode switch
        {
            SecurityLevelErrors.DuplicateCode => nameof(SecurityLevelFormViewModel.Code),
            SecurityLevelErrors.DuplicateName => nameof(SecurityLevelFormViewModel.Name),
            _ => string.Empty,
        };

        ModelState.AddModelError(key, errorMessage);
    }
}
