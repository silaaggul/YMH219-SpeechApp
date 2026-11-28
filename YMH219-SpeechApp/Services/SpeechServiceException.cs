namespace SpeechApp.Services;

/// <summary>
/// Konuşma servislerinde (TTS/STT) oluşan hataları, kullanıcıya
/// doğrudan gösterilebilecek anlaşılır bir mesajla taşır.
/// </summary>
public sealed class SpeechServiceException : Exception
{
    public SpeechServiceException(string message) : base(message)
    {
    }

    public SpeechServiceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
