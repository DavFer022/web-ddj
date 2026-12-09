var playwrightArguments = args.Length == 0 ? new[] { "install", "chromium" } : args;
return Microsoft.Playwright.Program.Main(playwrightArguments);
