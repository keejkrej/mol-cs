namespace MolCs.Core;

public readonly record struct Bond(int AtomIndexA, int AtomIndexB, byte Order = 1);
