using System.Linq;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Api.Responses
{
    [TestFixture]
    public sealed class GetTagsResponseTests
    {
        [Test]
        public void GivenTagPage_WhenConstructingResponse_ThenTagsAndPaginationMetadataAreMapped()
        {
            PagedResult<string> pagedTags = new(["memory", "profile"], 2, 4, 6, 2);

            GetTagsResponse response = new(pagedTags);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Tags, Is.EqualTo(["memory", "profile"]));
                Assert.That(response.Count, Is.EqualTo(2));
                Assert.That(response.Page, Is.EqualTo(2));
                Assert.That(response.PageSize, Is.EqualTo(4));
                Assert.That(response.TotalCount, Is.EqualTo(6));
                Assert.That(response.TotalPages, Is.EqualTo(2));
                Assert.That(response.HasMore, Is.False);
                Assert.That(response.NextPage, Is.Null);
            }
        }

        [Test]
        public void GivenNoTags_WhenConstructingResponse_ThenCountIsZeroAndTagsAreEmpty()
        {
            GetTagsResponse response = new(new PagedResult<string>([], 1, 50, 0, 0));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Tags, Is.Empty);
                Assert.That(response.Count, Is.Zero);
                Assert.That(response.TotalCount, Is.Zero);
                Assert.That(response.TotalPages, Is.Zero);
                Assert.That(response.HasMore, Is.False);
                Assert.That(response.NextPage, Is.Null);
            }
        }
    }
}
