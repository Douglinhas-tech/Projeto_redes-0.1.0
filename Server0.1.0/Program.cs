// See https://aka.ms/new-console-template for more information
using Server1._2.GAME;
using System.Diagnostics;
using System.Runtime.InteropServices;


[DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
static extern uint SetThreadExecutionState(uint esFlags);
const uint ES_CONTINUOUS = 0x80000000;
const uint ES_SYSTEM_REQUIRED = 0x00000001;


Kernel world;


world = new Kernel();

bool isRunning = true;
float targetTickRate = 120.0f;
float targetFrameTime = 1.0f / targetTickRate;

run();

void run()
{
    SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);

    // 1. Eleva a prioridade para o Windows não "esquecer" do processo no Alt+Tab
    using (Process p = Process.GetCurrentProcess())
    {
        p.PriorityClass = ProcessPriorityClass.High;
    }

    // 2. Força o clock do Windows a 1ms (fundamental para Thread.Sleep ser minimamente útil)
    WindowsTimerResolution.TimeBeginPeriod(1);

    Stopwatch sw = Stopwatch.StartNew();
    double lastTime = sw.Elapsed.TotalSeconds;
    double timerHelper = 0;
    int tickCount = 0;

    Console.WriteLine($"[Main] Loop iniciado com precisão de alta prioridade. Target: {targetFrameTime:F4}s");

    while (isRunning)
    {
        double currentTime = sw.Elapsed.TotalSeconds;
        float deltaTime = (float)(currentTime - lastTime);

        // Proteção contra saltos gigantes de tempo (ex: se o debug travar a thread)
        if (deltaTime > 0.20f) deltaTime = targetFrameTime;

        lastTime = currentTime;

        // EXECUÇÃO DO MUNDO
        world.Update(deltaTime);

        // --- CONTROLE DE ESPERA PROFISSIONAL (HÍBRIDO) ---
        double timeWorked = sw.Elapsed.TotalSeconds - currentTime;
        double waitTime = targetFrameTime - timeWorked;

        if (waitTime > 0)
        {
            // Se faltar mais de 2ms, devolvemos o controle ao SO (Economiza CPU)
            // Usamos 2ms de margem porque o Sleep(1) pode durar até 1.99ms
            if (waitTime > 0.002)
            {
                Thread.Sleep((int)(waitTime * 1000) - 2);
            }

            // SPIN-WAIT: O segredo da precisão.
            // "Queima" os microsegundos restantes em um loop ultra-rápido
            // Isso garante que você saia do loop no instante exato do próximo frame
            while (sw.Elapsed.TotalSeconds - currentTime < targetFrameTime)
            {
                // Thread.SpinWait(1) instrui o processador que estamos em um loop de espera
                // É muito mais eficiente que um loop vazio ou Thread.Yield
                Thread.SpinWait(1);
            }
        }
    }

    WindowsTimerResolution.TimeEndPeriod(1);
}
public static class WindowsTimerResolution
{
    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    public static extern uint TimeBeginPeriod(uint uMilliseconds);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    public static extern uint TimeEndPeriod(uint uMilliseconds);
}