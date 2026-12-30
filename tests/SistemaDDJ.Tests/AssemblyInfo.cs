using Xunit;

// All integration collections share the same isolated *_tests PostgreSQL database,
// including the Playwright browser hosts, so they must not run concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
