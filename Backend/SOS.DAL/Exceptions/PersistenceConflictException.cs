namespace SOS.DAL.Exceptions;

public sealed class PersistenceConflictException(Exception inner) : Exception("A unique record already exists.", inner);
