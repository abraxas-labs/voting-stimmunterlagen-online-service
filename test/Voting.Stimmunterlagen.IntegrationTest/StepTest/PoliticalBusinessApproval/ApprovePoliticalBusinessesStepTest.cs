// (c) Copyright by Abraxas Informatik AG
// For license information see LICENSE file

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Voting.Stimmunterlagen.IntegrationTest.Helpers;
using Voting.Stimmunterlagen.IntegrationTest.MockData;
using Voting.Stimmunterlagen.Proto.V1.Models;
using Voting.Stimmunterlagen.Proto.V1.Requests;
using Xunit;

namespace Voting.Stimmunterlagen.IntegrationTest.StepTest.PoliticalBusinessApproval;

public class ApprovePoliticalBusinessesStepTest : BaseWriteableStepTest
{
    public ApprovePoliticalBusinessesStepTest(TestApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task ShouldWork()
    {
        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            Step.PoliticalBusinessesApproval,
            true);

        var printJobs = await RunOnDb(db => db.PrintJobs
            .Where(x =>
                x.DomainOfInfluence!.ContestId == ContestMockData.BundFutureGuid
                && x.DomainOfInfluence!.SecureConnectId == MockDataSeeder.SecureConnectTenantIds.StadtGossau)
            .ToListAsync());
        printJobs.Should().NotBeEmpty();
        printJobs.All(x => x.State == Data.Models.PrintJobState.SubmissionOngoing).Should().BeTrue();
    }

    [Fact]
    public async Task ShouldNotUpdatePrintJobStateIfAllAttachmentsOnceDelivered()
    {
        await ModifyDbEntities<Data.Models.PrintJob>(
            x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            x => x.State = Data.Models.PrintJobState.ReadyForProcess);

        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            Step.PoliticalBusinessesApproval,
            true);

        var printJobs = await RunOnDb(db => db.PrintJobs
            .Where(x =>
                x.DomainOfInfluence!.ContestId == ContestMockData.BundFutureGuid
                && x.DomainOfInfluence!.SecureConnectId == MockDataSeeder.SecureConnectTenantIds.StadtGossau)
            .ToListAsync());
        printJobs.Should().NotBeEmpty();
        printJobs.All(x => x.State == Data.Models.PrintJobState.SubmissionOngoing).Should().BeFalse();
        printJobs.Any(x => x.State == Data.Models.PrintJobState.ReadyForProcess).Should().BeTrue();
    }

    [Fact]
    public async Task ShouldCreateStandardAttachment()
    {
        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            Step.PoliticalBusinessesApproval,
            true);

        var attachments = await RunOnDb(db => db.Attachments
            .Where(x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
            .ToListAsync());
        attachments.Should().HaveCount(1);
        var attachment = attachments.FirstOrDefault();
        attachment!.Category.Should().Be(Data.Models.AttachmentCategory.BallotEnvelopeStandard);
        attachment!.Station.Should().Be(11);
        attachment!.State.Should().Be(Data.Models.AttachmentState.Delivered);
    }

    [Fact]
    public async Task ShoulNotCreateStandardAttachmentIfExists()
    {
        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });

        var attachments = await RunOnDb(db => db.Attachments
            .Where(x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
            .ToListAsync());
        attachments.Should().HaveCount(1);
        var attachment = attachments.FirstOrDefault();
        attachment!.Category.Should().Be(Data.Models.AttachmentCategory.BallotEnvelopeStandard);
        attachment!.Station.Should().Be(11);
        attachment!.State.Should().Be(Data.Models.AttachmentState.Delivered);
        await ModifyDbEntities<Data.Models.StepState>(
            x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            x => x.Approved = false);

        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            Step.PoliticalBusinessesApproval,
            true);
        attachments = await RunOnDb(db => db.Attachments
            .Where(x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
            .ToListAsync());
        attachments.Should().HaveCount(1);
    }

    [Fact]
    public async Task ShouldNotCreateStandardAttachmentIfNoAttachmentStep()
    {
        var doi = await RunOnDb(db => db.ContestDomainOfInfluences
            .Where(x => x.Id == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
            .FirstOrDefaultAsync());

        await RunOnDb(async db =>
        {
            var stepStates = await db.StepStates
                .Where(s => s.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
                .ToListAsync();

            db.StepStates.RemoveRange(stepStates);
            await db.SaveChangesAsync();
        });

        await ModifyDbEntities<Data.Models.ContestDomainOfInfluence>(
            x => x.Id == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            x => x.StepStates = new List<Data.Models.StepState>
                {
                    new Data.Models.StepState
                    {
                        DomainOfInfluence = doi,
                        Step = Data.Models.Step.PoliticalBusinessesApproval,
                        Approved = false,
                    },
                });

        await StadtGossauElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureStadtGossauId,
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid,
            Step.PoliticalBusinessesApproval,
            true);

        var attachments = await RunOnDb(db => db.Attachments
            .Where(x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureStadtGossauGuid)
            .ToListAsync());
        attachments.Should().HaveCount(0);
    }

    [Fact]
    public async Task ShouldNotCreateStandardAttachmentIfContestManager()
    {
        var attachmentsCountBefore = await RunOnDb(db => db.Attachments
            .CountAsync(x =>
            x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid));
        await ModifyDbEntities<Data.Models.StepState>(
            x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid && x.Step == Data.Models.Step.PoliticalBusinessesApproval,
            x => x.Approved = false);
        await ModifyDbEntities<Data.Models.PrintJob>(
            x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid,
            x => x.State = Data.Models.PrintJobState.Empty);
        await AbraxasElectionAdminClient.ApproveAsync(new ApproveStepRequest
        {
            Step = Step.PoliticalBusinessesApproval,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid.ToString(),
        });
        await AssertStepApproved(
            DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid,
            Step.PoliticalBusinessesApproval,
            true);

        var attachments = await RunOnDb(db => db.Attachments
            .Where(x => x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedBundGuid)
            .ToListAsync());
        attachments.Should().HaveCount(attachmentsCountBefore);
    }
}
