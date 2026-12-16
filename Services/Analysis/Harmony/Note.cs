// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Note.cs) — unchanged except namespace
// (the original's System.Windows using was unused).
#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    public class Note
    {
        public Pitch  m_pitch;
        public ulong  m_duration = 0;

        public Note(Pitch pitch, uint dur)
        {
            m_pitch = pitch;
            m_duration = dur;
        }
        public override string ToString()
        {
            string durStr = m_duration == 0 ? "" : ",  Duration : " + m_duration.ToString();
            return m_pitch.ToString() + durStr;
        }
    }
}
