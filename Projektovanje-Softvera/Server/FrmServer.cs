namespace Server
{
    public partial class FrmServer : Form
    {
        private readonly string profileName;
        private readonly string settingsFile;

        private Server? server;

        public FrmServer(string profileName, string settingsFile, bool autoStart)
        {
            InitializeComponent();
            this.profileName = profileName;
            this.settingsFile = settingsFile;
            btnStop.Enabled = false;
            Text = $"Server ({profileName})";
            lblSettings.Text = $"Profil: {profileName}";

            if (autoStart)
            {
                Shown += (_, _) => StartServer();
            }
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            StartServer();
        }

        private void StartServer()
        {
            try
            {
                server = new Server(settingsFile);
                server.Start();
                lblSettings.Text = $"Profil: {profileName}   Adresa: {server.IpAddress}:{server.Port}   Backlog: {server.Backlog}";
                UpdateControls();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Greška pri pokretanju servera: {ex.Message}",
                    "Greska", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            try
            {
                server?.Stop();
                UpdateControls();
                ShowInstrumentationFailure();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Server nije uspeo da se zaustavi: {ex.Message}",
                    "Greska", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowInstrumentationFailure()
        {
            if (server?.InstrumentationFailure is Exception failure)
            {
                MessageBox.Show($"Merenja nisu potpuna, upis je prekinut: {failure.Message}",
                    "Upozorenje", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateControls()
        {
            bool running = server?.IsRunning == true;
            btnStart.Enabled = !running;
            btnStop.Enabled = running;
            txtStatus.Text = running ? "Server je pokrenut." : "Server je zaustavljen.";
        }

        private void FrmServer_FormClosing(object sender, FormClosingEventArgs e)
        {
            Environment.Exit(0);
        }
    }
}
