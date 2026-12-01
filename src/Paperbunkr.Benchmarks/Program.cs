using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Paperbunkr.Benchmarks.ReaderPipelineBenchmarks).Assembly).Run(args);
