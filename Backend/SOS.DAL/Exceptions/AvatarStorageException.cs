namespace SOS.DAL.Exceptions;

public sealed class AvatarStorageException(Exception? inner = null) : Exception("Avatar storage is unavailable.", inner);
