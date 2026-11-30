namespace DelightsBoutique.Domain.Exceptions;

public class DuplicateNameException(string name)
    : DomainException($"Product name '{name}' is already in use.")
{
    public string Name { get; } = name;
}
