using System.Diagnostics;

namespace AIChatko.Tests;

[Trait("Domain", "Recheck")]
public class IndependentRecheck
{
    [Fact]
    public async Task Silent_tests_detect_empty_callback_and_visibility_passes_15_isolated_runs()
    {
        const string script = """
        import os, pathlib, tempfile, subprocess, re
        from pathlib import Path
        def run(*cmd):
            result = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
            if result.returncode:
                raise RuntimeError(result.stdout[-3500:])
            return result.stdout.strip()
        root = Path(run('git','rev-parse','--show-toplevel'))
        os.chdir(root)
        with tempfile.TemporaryDirectory() as work:
            folder = Path(work)
            run('git','archive','HEAD','--output='+str(folder/'repo.tar'))
            os.chdir(folder)
            run('tar','-xf','repo.tar')
            Path('tests/AIChatko.Tests/IndependentRecheck.cs').unlink()
            js = Path('src/AIChatko/wwwroot/chat.js')
            assert run('git','hash-object',str(js)) == 'f5cecfb812de2ccad403b67699fb220f755eb5f9'
            assert run('git','hash-object','tests/AIChatko.Tests/LiveBrowserTests.cs') == '827c1885ef29f2e76eebd7d86a751ea7751b9f0b'
            run('dotnet','build','AIChatko.slnx','-c','Release')
            common = ['dotnet','test','AIChatko.slnx','-c','Release','--no-build','--filter']
            def execute(name, fault=False):
                result = subprocess.run(common+['FullyQualifiedName=AIChatko.Tests.LiveBrowserTests.'+name],
                    stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
                output = result.stdout
                print(name, result.returncode, flush=True)
                if fault:
                    assert result.returncode == 1 and 'Failed AIChatko.Tests.LiveBrowserTests.'+name in output, output[-2500:]
                    if name.startswith('Silent_connect'):
                        assert 'Expected: 2' in output and 'Actual:   0' in output, output[-2500:]
                    else:
                        assert 'Reconnecting' in output and 'Live' in output and 'Locator expected to have text' in output, output[-2500:]
                else:
                    assert result.returncode == 0 and re.search(r'Passed:\s+1,',output) and re.search(r'Total:\s+1,',output), output[-2500:]
            silent = ['Silent_connect_attempt_is_closed_after_two_missed_beats','Silent_open_stream_expires_without_a_native_error']
            for name in silent: execute(name)
            old = js.read_text()
            target = 'watchdog = setTimeout(() => { if (cycle === token) retry() }, 30000)'
            assert old.count(target) == 1
            js.write_text(old.replace(target, 'watchdog = setTimeout(() => {}, 30000)'))
            for name in silent: execute(name,True)
            js.write_text(old)
            assert run('git','hash-object',str(js)) == 'f5cecfb812de2ccad403b67699fb220f755eb5f9'
            for i in range(15): execute('Visibility_interrupts_capped_backoff_without_replaying_writes')
        """;
        var start = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(script);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, await stdout + await stderr);
    }
}
