// (c) Copyright by Abraxas Informatik AG
// For license information see LICENSE file

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Voting.Stimmunterlagen.Auth;
using Voting.Stimmunterlagen.Core.Mocks;
using Voting.Stimmunterlagen.IntegrationTest.Helpers;
using Voting.Stimmunterlagen.IntegrationTest.MockData;
using Voting.Stimmunterlagen.Proto.V1;
using Voting.Stimmunterlagen.Proto.V1.Models;
using Voting.Stimmunterlagen.Proto.V1.Requests;
using Xunit;

namespace Voting.Stimmunterlagen.IntegrationTest.DomainOfInfluenceVotingCardLayoutTests;

public class SetOverriddenDomainOfInfluenceVotingCardLayoutTest :
    BaseWriteableDbGrpcTest<DomainOfInfluenceVotingCardLayoutService.DomainOfInfluenceVotingCardLayoutServiceClient>
{
    private static readonly Guid DefaultContestGuid = ContestMockData.BundFutureApprovedGuid;

    public SetOverriddenDomainOfInfluenceVotingCardLayoutTest(TestApplicationFactory factory)
        : base(factory)
    {
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        await ModifyDbEntities<Data.Models.StepState>(
            x => x.DomainOfInfluence!.ContestId == DefaultContestGuid && x.Step == Data.Models.Step.PoliticalBusinessesApproval,
            x => x.Approved = true);
    }

    [Fact]
    public async Task ShouldWork()
    {
        await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(NewValidRequest());

        var layout = await RunOnDb(db => db.DomainOfInfluenceVotingCardLayouts
            .SingleAsync(x =>
                x.VotingCardType == Data.Models.VotingCardType.Swiss
                && x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid));
        layout.AllowCustom.Should().BeTrue();
        layout.TemplateId.Should().Be(DmDocServiceMock.TemplateSwiss.Id);
        layout.DomainOfInfluenceTemplateId.Should().BeNull();
        layout.OverriddenTemplateId.Should().Be(DmDocServiceMock.TemplateSwissArneggNotSeeded.Id);
        layout.EffectiveTemplateId.Should().Be(DmDocServiceMock.TemplateSwissArneggNotSeeded.Id);
        layout.VotingCardColor.Should().Be(Data.Models.VotingCardColor.Unspecified);
        layout.DomainOfInfluenceVotingCardColor.Should().BeNull();
        layout.OverriddenVotingCardColor.Should().Be(Data.Models.VotingCardColor.Yellow);
        layout.EffectiveVotingCardColor.Should().Be(Data.Models.VotingCardColor.Yellow);
    }

    [Fact]
    public async Task ShouldOverrideOptionsIfStistatMunicipality()
    {
        await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new()
        {
            TemplateId = DmDocServiceMock.TemplateSwissArneggNotSeeded.Id,
            VotingCardType = VotingCardType.Swiss,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
            DataConfiguration = new(),
            Color = VotingCardColor.Yellow,
        });

        var layout = await RunOnDb(db => db.DomainOfInfluenceVotingCardLayouts
            .SingleAsync(x =>
                x.VotingCardType == Data.Models.VotingCardType.Swiss
                && x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid));
        layout.DataConfiguration.IncludePersonId.Should().BeTrue();
        layout.DataConfiguration.IncludeDateOfBirth.Should().BeTrue();
    }

    [Fact]
    public async Task ShouldReset()
    {
        await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
        {
            VotingCardType = VotingCardType.Swiss,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
            DataConfiguration = new(),
        });

        var layout = await RunOnDb(db => db.DomainOfInfluenceVotingCardLayouts
            .SingleAsync(x =>
                x.VotingCardType == Data.Models.VotingCardType.Swiss
                && x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid));
        layout.AllowCustom.Should().BeTrue();
        layout.TemplateId.Should().Be(DmDocServiceMock.TemplateSwiss.Id);
        layout.DomainOfInfluenceTemplateId.Should().BeNull();
        layout.OverriddenTemplateId.Should().BeNull();
        layout.EffectiveTemplateId.Should().Be(DmDocServiceMock.TemplateSwiss.Id);
        layout.VotingCardColor.Should().Be(Data.Models.VotingCardColor.Unspecified);
        layout.DomainOfInfluenceVotingCardColor.Should().BeNull();
        layout.OverriddenVotingCardColor.Should().Be(Data.Models.VotingCardColor.Unspecified);
        layout.EffectiveVotingCardColor.Should().Be(Data.Models.VotingCardColor.Unspecified);
    }

    [Fact]
    public async Task ShouldThrowIfNotDoiManager()
    {
        await AssertStatus(
            async () => await AbraxasElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
            {
                TemplateId = DmDocServiceMock.TemplateSwissArnegg.Id,
                VotingCardType = VotingCardType.Swiss,
                DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
                DataConfiguration = new(),
                Color = VotingCardColor.Green,
            }),
            StatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldNotThrowIfNotAllowCustomAndOnlyUpdateConfiguration()
    {
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.AllowCustom = false);
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.DataConfiguration = new());

        await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
        {
            TemplateId = DmDocServiceMock.TemplateSwissArnegg.Id,
            VotingCardType = VotingCardType.Swiss,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
            DataConfiguration = new(),
            Color = VotingCardColor.Green,
        });

        var layout = await RunOnDb(db => db.DomainOfInfluenceVotingCardLayouts
            .SingleAsync(x =>
                x.VotingCardType == Data.Models.VotingCardType.Swiss
                && x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid));
        layout.AllowCustom.Should().BeFalse();
        layout.OverriddenVotingCardColor.Should().Be(Data.Models.VotingCardColor.Green);
        layout.OverriddenTemplateId.Should().Be(DmDocServiceMock.TemplateSwissArnegg.Id);
        layout.DataConfiguration.IncludePersonId.Should().BeTrue();
        layout.DataConfiguration.IncludeDateOfBirth.Should().BeTrue();
        layout.DataConfiguration.IncludeIsHouseholder.Should().BeFalse();
        layout.DataConfiguration.IncludeReligion.Should().BeFalse();
        layout.DataConfiguration.IncludeDomainOfInfluenceChurch.Should().BeFalse();
        layout.DataConfiguration.IncludeDomainOfInfluenceSchool.Should().BeFalse();
    }

    [Fact]
    public async Task ShouldNotThrowIfNotAllowCustomAndOnlyUpdateConfigurationWithNullValues()
    {
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.AllowCustom = false);
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.OverriddenVotingCardColor = null);
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.OverriddenTemplateId = null);
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.OverriddenTemplate = null);

        await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
        {
            TemplateId = null,
            VotingCardType = VotingCardType.Swiss,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
            DataConfiguration = new(),
            Color = VotingCardColor.Unspecified,
        });

        var layout = await RunOnDb(db => db.DomainOfInfluenceVotingCardLayouts
            .SingleAsync(x =>
                x.VotingCardType == Data.Models.VotingCardType.Swiss
                && x.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid));
        layout.AllowCustom.Should().BeFalse();
        layout.OverriddenVotingCardColor.Should().BeNull();
        layout.OverriddenTemplateId.Should().BeNull();
        layout.DataConfiguration.IncludePersonId.Should().BeTrue();
        layout.DataConfiguration.IncludeDateOfBirth.Should().BeTrue();
        layout.DataConfiguration.IncludeIsHouseholder.Should().BeFalse();
        layout.DataConfiguration.IncludeReligion.Should().BeFalse();
        layout.DataConfiguration.IncludeDomainOfInfluenceChurch.Should().BeFalse();
        layout.DataConfiguration.IncludeDomainOfInfluenceSchool.Should().BeFalse();
    }

    [Fact]
    public async Task ShouldThrowIfNotAllowCustomAndChangedTemplate()
    {
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.AllowCustom = false);
        await AssertStatus(
            async () => await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
            {
                TemplateId = DmDocServiceMock.TemplateSwissArneggNotSeeded.Id,
                VotingCardType = VotingCardType.Swiss,
                DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
                DataConfiguration = new(),
                Color = VotingCardColor.Green,
            }),
            StatusCode.InvalidArgument,
            "custom layout is not allowed");
    }

    [Fact]
    public async Task ShouldThrowIfNotAllowCustomAndChangedColor()
    {
        await ModifyDbEntities<Data.Models.DomainOfInfluenceVotingCardLayout>(
         l => l.VotingCardType == Data.Models.VotingCardType.Swiss && l.DomainOfInfluenceId == DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggGuid,
         l => l.AllowCustom = false);
        await AssertStatus(
            async () => await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
            {
                TemplateId = DmDocServiceMock.TemplateSwissArnegg.Id,
                VotingCardType = VotingCardType.Swiss,
                DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
                DataConfiguration = new(),
                Color = VotingCardColor.Blue,
            }),
            StatusCode.InvalidArgument,
            "custom layout is not allowed");
    }

    [Fact]
    public async Task ShouldThrowIfContestLocked()
    {
        await AssertStatus(
            async () => await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(new SetOverriddenDomainOfInfluenceVotingCardLayoutRequest
            {
                TemplateId = DmDocServiceMock.TemplateSwissArnegg.Id,
                VotingCardType = VotingCardType.Swiss,
                DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundArchivedGemeindeArneggId,
                DataConfiguration = new(),
                Color = VotingCardColor.Green,
            }),
            StatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldThrowIfContestPastSignUpDeadline()
    {
        await SetContestBundFutureApprovedToPastSignUpDeadline();
        await AssertStatus(
            async () => await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(NewValidRequest()),
            StatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldThrowIfPoliticalBusinessesNotApproved()
    {
        await ModifyDbEntities<Data.Models.StepState>(
            x => x.DomainOfInfluence!.ContestId == DefaultContestGuid && x.Step == Data.Models.Step.PoliticalBusinessesApproval,
            x => x.Approved = false);

        await AssertStatus(
            async () => await GemeindeArneggElectionAdminClient.SetOverriddenLayoutAsync(NewValidRequest()),
            StatusCode.InvalidArgument,
            "The political businesses step is not approved yet.");
    }

    protected override async Task AuthorizationTestCall(
        DomainOfInfluenceVotingCardLayoutService.DomainOfInfluenceVotingCardLayoutServiceClient service)
    {
        await service.SetOverriddenLayoutAsync(new());
    }

    protected override IEnumerable<string> UnauthorizedRoles()
    {
        yield return NoRole;
        yield return Roles.PrintJobManager;
    }

    private SetOverriddenDomainOfInfluenceVotingCardLayoutRequest NewValidRequest()
    {
        return new()
        {
            TemplateId = DmDocServiceMock.TemplateSwissArneggNotSeeded.Id,
            VotingCardType = VotingCardType.Swiss,
            DomainOfInfluenceId = DomainOfInfluenceMockData.ContestBundFutureApprovedGemeindeArneggId,
            DataConfiguration = new()
            {
                IncludeDateOfBirth = true,
                IncludeReligion = true,
            },
            Color = VotingCardColor.Yellow,
        };
    }
}
