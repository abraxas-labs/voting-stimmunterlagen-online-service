// (c) Copyright by Abraxas Informatik AG
// For license information see LICENSE file

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Voting.Stimmunterlagen.Core.Exceptions;
using Voting.Stimmunterlagen.Data.Models;
using Voting.Stimmunterlagen.Data.QueryableExtensions;
using Voting.Stimmunterlagen.Data.Repositories;

namespace Voting.Stimmunterlagen.Core.Managers.Steps;

public class ApprovePoliticalBusinessesStepManager : ISingleStepManager
{
    private readonly IDbRepository<ContestDomainOfInfluence> _doiRepo;
    private readonly AttachmentManager _attachmentManager;
    private readonly PoliticalBusinessManager _pbManager;

    public ApprovePoliticalBusinessesStepManager(
        IDbRepository<ContestDomainOfInfluence> doiRepo,
        AttachmentManager attachmentManager,
        PoliticalBusinessManager pbManager)
    {
        _doiRepo = doiRepo;
        _attachmentManager = attachmentManager;
        _pbManager = pbManager;
    }

    public Step Step => Step.PoliticalBusinessesApproval;

    public Task Approve(Guid domainOfInfluenceId, string tenantId, CancellationToken ct)
        => SetApproved(domainOfInfluenceId, tenantId, true, ct);

    public Task Revert(Guid domainOfInfluenceId, string tenantId, CancellationToken ct)
        => SetApproved(domainOfInfluenceId, tenantId, false, ct);

    private static bool HasStandardEnvelope(ContestDomainOfInfluence doi)
    {
        return doi.Attachments?.Any(x => x.Category == AttachmentCategory.BallotEnvelopeStandard) ?? false;
    }

    private static bool CanCreateStandardEnvelope(ContestDomainOfInfluence doi, List<PoliticalBusiness> allowedPbs)
    {
        var hasAllowedPoliticalBusinesses = allowedPbs.Count > 0;

        var isManagedChCtOrBz =
            doi.Role == ContestRole.Manager &&
            (doi.Type == DomainOfInfluenceType.Ch ||
             doi.Type == DomainOfInfluenceType.Ct ||
             doi.Type == DomainOfInfluenceType.Bz);

        var hasAttachmentsStep =
            doi.StepStates!.Any(x => x.Step == Step.Attachments);

        return hasAllowedPoliticalBusinesses
            && !isManagedChCtOrBz
            && hasAttachmentsStep
            && !HasStandardEnvelope(doi);
    }

    private async Task SetApproved(Guid domainOfInfluenceId, string tenantId, bool approved, CancellationToken ct)
    {
        var dois = await _doiRepo
            .Query()
            .WhereIsManager(tenantId)
            .Include(x => x.PrintJob)
            .ToListAsync(ct);

        SetPrintJobState(dois, approved);
        if (approved)
        {
            await SetStandardAttachment(domainOfInfluenceId, tenantId);
        }

        await _doiRepo.UpdateRange(dois);
    }

    private void SetPrintJobState(IEnumerable<ContestDomainOfInfluence> dois, bool approved)
    {
        foreach (var doi in dois)
        {
            if (doi.PrintJob == null || doi.PrintJob.AllAttachmentsOnceDelivered())
            {
                continue;
            }

            doi.PrintJob.State = approved
                ? PrintJobState.SubmissionOngoing
                : PrintJobState.Empty;
        }
    }

    private async Task SetStandardAttachment(Guid doiId, string tenantId)
    {
        var doi = await _doiRepo
            .Query()
            .AsSplitQuery()
            .WhereIsManager(tenantId)
            .Include(x => x.PrintJob)
            .Include(x => x.Attachments)
            .Include(x => x.Contest!.PoliticalBusinesses)
            .Include(x => x.StepStates)
            .Include(x => x.PoliticalBusinessPermissionEntries!)
                .ThenInclude(x => x.PoliticalBusiness!.DomainOfInfluence)
            .FirstOrDefaultAsync(x => x.Id == doiId)
            ?? throw new EntityNotFoundException(nameof(ContestDomainOfInfluence), doiId);

        var allowedPbs = _pbManager.ListAttachmentAccessible(doi);

        if (CanCreateStandardEnvelope(doi, allowedPbs))
        {
            await _attachmentManager.CreateStandardBallotEnvelope(doi.Id, doi.Contest!.AttachmentDeliveryDeadline, allowedPbs);
        }
    }
}
