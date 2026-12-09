using System.Collections.Generic;

using ModelContextProtocol.Protocol;

using NUnit.Framework;

using NuxAiMemoryStore.Configuration;
using NuxAiMemoryStore.Mcp;

namespace NuxAiMemoryStore.UnitTests.Mcp
{
    [TestFixture]
    public sealed class MemoryLanguageFilterTests
    {
        [Test]
        public void GivenEnforcedLanguage_WhenApplyingLanguage_ThenWriteToolsRequireBritishEnglish()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            Tool update = new() { Name = "memory_update", Description = "Revise a memory." };
            MemorySettings settings = new();

            MemoryLanguageFilter.ApplyLanguage([add, update], settings);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(add.Description, Does.Contain("British English"));
                Assert.That(add.Description, Does.Contain("content, summary, tags and source"));
                Assert.That(update.Description, Does.Contain("British English"));
            }
        }

        [Test]
        public void GivenConfiguredLanguage_WhenApplyingLanguage_ThenTheConfiguredLanguageIsUsed()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            MemorySettings settings = new() { Language = "American English" };

            MemoryLanguageFilter.ApplyLanguage([add], settings);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(add.Description, Does.Contain("American English"));
                Assert.That(add.Description, Does.Not.Contain("British English"));
            }
        }

        [Test]
        public void GivenDisabledEnforcement_WhenApplyingLanguage_ThenDescriptionsRemainUnchanged()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            MemorySettings settings = new() { IsLanguageEnforced = false };

            MemoryLanguageFilter.ApplyLanguage([add], settings);

            Assert.That(add.Description, Is.EqualTo("Create a memory."));
        }

        [Test]
        public void GivenBlankConfiguredLanguage_WhenApplyingLanguage_ThenBritishEnglishIsUsed()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            MemorySettings settings = new() { Language = " " };

            MemoryLanguageFilter.ApplyLanguage([add], settings);

            Assert.That(add.Description, Does.Contain("British English"));
        }

        [Test]
        public void GivenSearchAndTagTools_WhenApplyingLanguage_ThenConfiguredLanguageIsRequired()
        {
            Tool getByTag = new() { Name = "memory_get_by_tag", Description = "Get by tag." };
            Tool getSummariesByTag = new() { Name = "memory_get_summaries_by_tag", Description = "Get summaries by tag." };
            Tool search = new() { Name = "memory_search", Description = "Search memories." };
            Tool searchSummaries = new() { Name = "memory_search_summaries", Description = "Search summaries." };
            MemorySettings settings = new() { Language = "Norwegian" };

            MemoryLanguageFilter.ApplyLanguage([getByTag, getSummariesByTag, search, searchSummaries], settings);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(getByTag.Description, Does.Contain("Norwegian").And.Contain("the tag must use it"));
                Assert.That(getSummariesByTag.Description, Does.Contain("Norwegian").And.Contain("the tag must use it"));
                Assert.That(search.Description, Does.Contain("Norwegian").And.Contain("search terms must use it"));
                Assert.That(searchSummaries.Description, Does.Contain("Norwegian").And.Contain("search terms must use it"));
            }
        }

        [Test]
        public void GivenReadTools_WhenApplyingLanguage_ThenDescriptionsRemainUnchanged()
        {
            Tool getAll = new() { Name = "memory_get_all", Description = "Read memories." };
            MemorySettings settings = new();

            MemoryLanguageFilter.ApplyLanguage([getAll], settings);

            Assert.That(getAll.Description, Is.EqualTo("Read memories."));
        }

        [Test]
        public void GivenAnAppliedDescription_WhenApplyingAgain_ThenTheLanguageSentenceIsNotDuplicated()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            MemorySettings settings = new();

            MemoryLanguageFilter.ApplyLanguage([add], settings);
            string first = add.Description;
            MemoryLanguageFilter.ApplyLanguage([add], settings);
            string second = add.Description;

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void GivenAnAppliedDescription_WhenDisablingEnforcement_ThenTheLanguageSentenceIsRemoved()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };

            MemoryLanguageFilter.ApplyLanguage([add], new MemorySettings());
            MemoryLanguageFilter.ApplyLanguage([add], new MemorySettings { IsLanguageEnforced = false });

            Assert.That(add.Description, Is.EqualTo("Create a memory."));
        }

        [Test]
        public void GivenWriteTools_WhenApplyingLanguage_ThenTheLanguageRequirementFollowsTheExistingDescription()
        {
            Tool add = new() { Name = "memory_add", Description = "Create a memory." };
            List<Tool> tools = [add];

            MemoryLanguageFilter.ApplyLanguage(tools, new MemorySettings());

            Assert.That(add.Description, Does.StartWith("Create a memory."));
        }
    }
}