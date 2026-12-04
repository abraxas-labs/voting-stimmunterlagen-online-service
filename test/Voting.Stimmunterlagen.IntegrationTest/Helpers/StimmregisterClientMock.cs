// (c) Copyright by Abraxas Informatik AG
// For license information see LICENSE file

using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Moq;
using RichardSzalay.MockHttp;
using Voting.Stimmregister.Proto.V1.Services;
using Voting.Stimmregister.Proto.V1.Services.Requests;
using Voting.Stimmregister.Proto.V1.Services.Responses;
using Voting.Stimmunterlagen.IntegrationTest.MockData.Stimmregister;
using Voting.Stimmunterlagen.IntegrationTest.TestFiles;

namespace Voting.Stimmunterlagen.IntegrationTest.Helpers;

public static class StimmregisterClientMock
{
    private static readonly string TestFile1Content = File.ReadAllText(Ech0045TestFiles.File1);
    private static readonly string StistatTestFile1Content = File.ReadAllText(StistatTestFiles.File1);

    /// <summary>
    /// Creates a delegating handler which responds with mocked data without calling the inner handler.
    /// A delegating handler is used instead of replacing the primary handler,
    /// since certificate pinning can only be attached to a real primary handler.
    /// </summary>
    /// <returns>The mocked delegating handler.</returns>
    public static DelegatingHandler CreateHttpClientMock()
    {
        var mock = new MockHttpMessageHandler();
        mock.When("*/v1/export/ech-0045")
            .Respond("text/xml", TestFile1Content);
        mock.When("*/v1/export/stistat")
            .Respond("text/csv", StistatTestFile1Content);
        return new MockDelegatingHandler(mock);
    }

    public static void ConfigureFilterClientMock(Mock<FilterService.FilterServiceClient> mock)
    {
        mock
            .Setup(x => x.GetAllAsync(It.IsAny<FilterServiceGetAllRequest>(), null, null, CancellationToken.None))
            .Returns(GrpcTestUtils.CreateAsyncUnaryCall(new FilterServiceGetAllResponse
            {
                Filters = { StimmregisterFilterMockData.All },
            }));

        mock
            .Setup(x => x.GetSingleAsync(It.IsAny<FilterServiceGetSingleRequest>(), null, null, CancellationToken.None))
            .Returns((FilterServiceGetSingleRequest request, Metadata _, DateTime? _, CancellationToken _) =>
            {
                if (StimmregisterFilterMockData.Get(request.FilterId) is { } filter)
                {
                    return GrpcTestUtils.CreateAsyncUnaryCall(new FilterServiceGetSingleResponse { Filter = filter });
                }

                return GrpcTestUtils.CreateAsyncUnaryCall<FilterServiceGetSingleResponse>(StatusCode.NotFound);
            });

        mock
            .Setup(x => x.GetSingleVersionAsync(It.IsAny<FilterServiceGetSingleVersionRequest>(), null, null, CancellationToken.None))
            .Returns((FilterServiceGetSingleVersionRequest request, Metadata _, DateTime? _, CancellationToken _) =>
            {
                if (StimmregisterFilterMockData.GetByVersionId(request.FilterVersionId) is { } filterAndVersion)
                {
                    return GrpcTestUtils.CreateAsyncUnaryCall(new FilterServiceGetSingleFilterVersionResponse
                    {
                        Filter = filterAndVersion.Filter,
                        FilterVersion = filterAndVersion.Version,
                    });
                }

                return GrpcTestUtils.CreateAsyncUnaryCall<FilterServiceGetSingleFilterVersionResponse>(StatusCode.NotFound);
            });

        mock
            .Setup(x => x.GetMetadataAsync(It.IsAny<FilterServicePreviewMetadataRequest>(), null, null, CancellationToken.None))
            .Returns((FilterServicePreviewMetadataRequest request, Metadata _, DateTime? _, CancellationToken _) =>
            {
                if (StimmregisterFilterMockData.Get(request.FilterId) != null)
                {
                    return GrpcTestUtils.CreateAsyncUnaryCall(new FilterServicePreviewMetadataResponse
                    {
                        CountOfPersons = 10,
                        CountOfInvalidPersons = 3,
                    });
                }

                return GrpcTestUtils.CreateAsyncUnaryCall<FilterServicePreviewMetadataResponse>(StatusCode.NotFound);
            });

        mock
            .Setup(x => x.CreateVersionAsync(It.IsAny<FilterServiceCreateFilterVersionRequest>(), null, null, CancellationToken.None))
            .Returns((FilterServiceCreateFilterVersionRequest request, Metadata _, DateTime? _, CancellationToken _) =>
            {
                if (request.FilterId == StimmregisterFilterMockData.SwissWithVotingRightId)
                {
                    return GrpcTestUtils.CreateAsyncUnaryCall(new FilterServiceCreateVersionResponse
                    {
                        Id = StimmregisterFilterMockData.SwissWithVotingRightVersion4NewCreatedId,
                    });
                }

                return GrpcTestUtils.CreateAsyncUnaryCall<FilterServiceCreateVersionResponse>(StatusCode.NotFound);
            });
    }

    private sealed class MockDelegatingHandler : DelegatingHandler
    {
        private readonly HttpMessageInvoker _mockInvoker;

        public MockDelegatingHandler(HttpMessageHandler mockHandler)
        {
            _mockInvoker = new HttpMessageInvoker(mockHandler, false);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _mockInvoker.SendAsync(request, cancellationToken);
    }
}
