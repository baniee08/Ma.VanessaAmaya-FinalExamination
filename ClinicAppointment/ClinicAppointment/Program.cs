using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ClinicAppointment
{
    public class Appointment
    {
        public string recordId { get; set; }
        public string patientName { get; set; }
        public string doctorName { get; set; }
        public DateTime appointmentDate { get; set; }
        public string department { get; set; }
        public string notes { get; set; }
        public DateTime createdAt { get; set; }
        public DateTime updatedAt { get; set; }
        public bool isActive { get; set; }
        public string checksum { get; set; }

        public Appointment()
        {
            recordId = "";
            patientName = "";
            doctorName = "";
            department = "";
            notes = "";
            isActive = true;
            checksum = "";
        }

        public string ToCsv()
        {
            return recordId + "|" + patientName + "|" + doctorName + "|" +
                   appointmentDate.ToString("yyyy-MM-dd HH:mm") + "|" +
                   department + "|" + notes + "|" +
                   createdAt.ToString("yyyy-MM-dd HH:mm") + "|" +
                   updatedAt.ToString("yyyy-MM-dd HH:mm") + "|" +
                   (isActive ? "1" : "0") + "|" + checksum;
        }

        public static Appointment FromCsv(string line)
        {
            try
            {
                string[] parts = line.Split('|');
                if (parts.Length < 10) return null;

                Appointment appt = new Appointment();
                appt.recordId = parts[0];
                appt.patientName = parts[1];
                appt.doctorName = parts[2];
                appt.appointmentDate = DateTime.Parse(parts[3]);
                appt.department = parts[4];
                appt.notes = parts[5];
                appt.createdAt = DateTime.Parse(parts[6]);
                appt.updatedAt = DateTime.Parse(parts[7]);
                appt.isActive = (parts[8] == "1");
                appt.checksum = parts[9];
                return appt;
            }
            catch
            {
                return null;
            }
        }
    }

    public class AuditLogger
    {
        private string _logFilePath;

        public AuditLogger(string folderPath)
        {
            _logFilePath = folderPath + "\\audit.log";
        }

        public void LogAction(string actionType, string details)
        {
            string logLine = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] [ACTION:" + actionType + "] " + details;
            try
            {
                using (StreamWriter sw = File.AppendText(_logFilePath))
                {
                    sw.WriteLine(logLine);
                }
            }
            catch { }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(logLine);
            Console.ResetColor();
        }

        public void LogError(string actionType, string details)
        {
            string logLine = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] [ERROR:" + actionType + "] " + details;
            try
            {
                using (StreamWriter sw = File.AppendText(_logFilePath))
                {
                    sw.WriteLine(logLine);
                }
            }
            catch { }
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(logLine);
            Console.ResetColor();
        }
    }

    public class ValidationService
    {
        public bool ValidateRecord(Appointment appt, ref string errorMessage)
        {
            errorMessage = "";
            if (string.IsNullOrWhiteSpace(appt.patientName))
                errorMessage = "Patient Name is required.";
            else if (string.IsNullOrWhiteSpace(appt.doctorName))
                errorMessage = "Doctor Name is required.";
            else if (string.IsNullOrWhiteSpace(appt.department))
                errorMessage = "Department is required.";
            else if (appt.appointmentDate < DateTime.Now.AddDays(-1))
                errorMessage = "Appointment date cannot be in the past.";

            return string.IsNullOrEmpty(errorMessage);
        }
    }

    public class FileService
    {
        private string _dataFolder = "Data";
        private string _dataFile = "appointments.txt";
        private AuditLogger _auditLogger;

        public FileService()
        {
            _auditLogger = new AuditLogger(_dataFolder);
            InitializeStorage();
        }

        public void InitializeStorage()
        {
            try
            {
                if (!Directory.Exists(_dataFolder))
                {
                    Directory.CreateDirectory(_dataFolder);
                    Console.WriteLine("Created folder: " + _dataFolder);
                }
                if (!File.Exists(GetFilePath()))
                {
                    File.Create(GetFilePath()).Close();
                    Console.WriteLine("Created file: " + _dataFile);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error: " + ex.Message);
            }
        }

        public string GetFilePath()
        {
            return _dataFolder + "\\" + _dataFile;
        }

        public string ComputeChecksum(Appointment appt)
        {
            string data = appt.recordId + "|" + appt.patientName + "|" + appt.doctorName + "|" +
                         appt.appointmentDate.ToString("yyyy-MM-dd HH:mm") + "|" + appt.department + "|" + appt.isActive;
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(data));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                {
                    sb.Append(bytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public List<Appointment> LoadRecords()
        {
            List<Appointment> list = new List<Appointment>();
            try
            {
                if (!File.Exists(GetFilePath())) return list;
                string[] lines = File.ReadAllLines(GetFilePath());
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    Appointment appt = Appointment.FromCsv(line);
                    if (appt != null)
                    {
                        string originalChecksum = appt.checksum;
                        string recomputedChecksum = ComputeChecksum(appt);

                        if (originalChecksum == recomputedChecksum)
                        {
                            list.Add(appt);
                        }
                        else
                        {
                            _auditLogger.LogError("CHECKSUM", "Corrupted record detected: " + appt.recordId);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _auditLogger.LogError("LOAD", ex.Message);
            }
            return list;
        }

        public void SaveRecords(List<Appointment> appointments)
        {
            try
            {
                using (StreamWriter sw = new StreamWriter(GetFilePath(), false))
                {
                    foreach (Appointment appt in appointments)
                    {
                        sw.WriteLine(appt.ToCsv());
                    }
                }
            }
            catch (Exception ex)
            {
                _auditLogger.LogError("SAVE", ex.Message);
            }
        }

        public AuditLogger GetAuditLogger()
        {
            return _auditLogger;
        }
    }

    public class ReportGenerator
    {
        private FileService _fileService;

        public ReportGenerator(FileService fileService)
        {
            _fileService = fileService;
        }

        public void GenerateReport()
        {
            List<Appointment> records = _fileService.LoadRecords();
            Console.Write("Enter Doctor Name: ");
            string docName = Console.ReadLine();

            List<Appointment> report = new List<Appointment>();
            foreach (Appointment r in records)
            {
                if (r.isActive && r.doctorName.ToLower().Contains(docName.ToLower()))
                {
                    report.Add(r);
                }
            }

            // Sort by date
            report.Sort(delegate(Appointment a, Appointment b)
            {
                return a.appointmentDate.CompareTo(b.appointmentDate);
            });

            Console.WriteLine("\n=================================");
            Console.WriteLine(" Appointment Report: Dr. " + docName);
            Console.WriteLine("===================================");
            if (report.Count == 0)
            {
                Console.WriteLine("No records found.");
            }
            else
            {
                foreach (Appointment r in report)
                {
                    Console.WriteLine("[" + r.appointmentDate.ToString("yyyy-MM-dd") + "] Patient: " + r.patientName + " | Dept: " + r.department);
                }
                Console.WriteLine("Total Appointments: " + report.Count);
            }
            Console.WriteLine("=================================\n");
        }
    }

    public class ClinicController
    {
        private FileService _fileService;
        private ValidationService _validationService;
        private ReportGenerator _reportGenerator;
        private List<Appointment> _records;

        public ClinicController()
        {
            _fileService = new FileService();
            _validationService = new ValidationService();
            _reportGenerator = new ReportGenerator(_fileService);
            _records = _fileService.LoadRecords();
            _fileService.GetAuditLogger().LogAction("STARTUP", "Application started.");
        }

        public void AddRecord()
        {
            try
            {
                Appointment appt = new Appointment();
                appt.recordId = Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
                appt.createdAt = DateTime.Now;
                appt.updatedAt = DateTime.Now;

                Console.Write("Enter Patient Name: ");
                appt.patientName = Console.ReadLine().Replace("|", "/");
                Console.Write("Enter Doctor Name: ");
                appt.doctorName = Console.ReadLine().Replace("|", "/");
                Console.Write("Enter Department: ");
                appt.department = Console.ReadLine().Replace("|", "/");
                Console.Write("Enter Appointment Date (yyyy-MM-dd HH:mm): ");
                string dateInput = Console.ReadLine();
                DateTime dt;
                if (DateTime.TryParse(dateInput, out dt))
                {
                    appt.appointmentDate = dt;
                }
                else
                {
                    Console.WriteLine("Invalid date format.");
                    _fileService.GetAuditLogger().LogError("ADD", "Invalid appointment date entered.");
                    return;
                }
                Console.Write("Enter Notes: ");
                appt.notes = Console.ReadLine().Replace("|", "/");

                string error = "";
                if (_validationService.ValidateRecord(appt, ref error))
                {
                    appt.checksum = _fileService.ComputeChecksum(appt);
                    _records.Add(appt);
                    _fileService.SaveRecords(_records);
                    _fileService.GetAuditLogger().LogAction("ADD", "Record " + appt.recordId + " added.");
                    Console.WriteLine("Record added successfully.");
                }
                else
                {
                    Console.WriteLine("Validation Error: " + error);
                    _fileService.GetAuditLogger().LogError("ADD", error);
                }
            }
            catch (Exception ex)
            {
                _fileService.GetAuditLogger().LogError("ADD", ex.Message);
            }
        }

        public void ViewRecords()
        {
            Console.Write("Search by Patient Name (or press Enter): ");
            string search = Console.ReadLine();

            List<Appointment> list = new List<Appointment>();
            foreach (Appointment r in _records)
            {
                if (!r.isActive) continue;
                if (string.IsNullOrWhiteSpace(search) || r.patientName.ToLower().Contains(search.ToLower()))
                {
                    list.Add(r);
                }
            }

            Console.WriteLine("\n--- RECORDS ---");
            if (list.Count == 0)
            {
                Console.WriteLine("No records found.");
                return;
            }

            foreach (Appointment r in list)
            {
                Console.WriteLine("ID: " + r.recordId + " | Patient: " + r.patientName + " | Dr: " + r.doctorName + " | Date: " + r.appointmentDate);
            }
            _fileService.GetAuditLogger().LogAction("VIEW", "Displayed " + list.Count + " records.");
        }

        public void UpdateRecord()
        {
            Console.Write("Enter Record ID to Update: ");
            string id = Console.ReadLine().ToUpper();
            Appointment appt = null;

            foreach (Appointment r in _records)
            {
                if (r.recordId == id && r.isActive)
                {
                    appt = r;
                    break;
                }
            }

            if (appt == null)
            {
                Console.WriteLine("Record not found.");
                _fileService.GetAuditLogger().LogError("UPDATE", "Record not found: " + id);
                return;
            }

            Console.WriteLine("Current Notes: " + appt.notes);
            Console.Write("Enter New Notes: ");
            string newNotes = Console.ReadLine();

            appt.notes = newNotes;
            appt.updatedAt = DateTime.Now;
            appt.checksum = _fileService.ComputeChecksum(appt);

            _fileService.SaveRecords(_records);
            _fileService.GetAuditLogger().LogAction("UPDATE", "Record " + id + " updated.");
            Console.WriteLine("Record updated successfully.");
        }

        public void DeleteRecord(bool isHard)
        {
            Console.Write("Enter Record ID: ");
            string id = Console.ReadLine().ToUpper();
            Appointment appt = null;

            foreach (Appointment r in _records)
            {
                if (r.recordId == id)
                {
                    appt = r;
                    break;
                }
            }

            if (appt == null)
            {
                Console.WriteLine("Record not found.");
                _fileService.GetAuditLogger().LogError("DELETE", "Record not found: " + id);
                return;
            }

            if (isHard)
            {
                _records.Remove(appt);
                _fileService.GetAuditLogger().LogAction("HARD_DELETE", "Record " + id + " deleted.");
            }
            else
            {
                appt.isActive = false;
                appt.updatedAt = DateTime.Now;
                appt.checksum = _fileService.ComputeChecksum(appt);
                _fileService.GetAuditLogger().LogAction("SOFT_DELETE", "Record " + id + " marked inactive.");
            }

            _fileService.SaveRecords(_records);
            if (isHard)
                Console.WriteLine("Record hard deleted.");
            else
                Console.WriteLine("Record soft deleted.");
        }

        public void GenerateReport()
        {
            _reportGenerator.GenerateReport();
            _fileService.GetAuditLogger().LogAction("REPORT", "Report generated.");
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            ClinicController controller = new ClinicController();
            string choice;

            while (true)
            {
                Console.WriteLine("\n========== CLINIC APPOINTMENTS MENU ==========");
                Console.WriteLine("1. Add Appointment Record");
                Console.WriteLine("2. View Appointment Records");
                Console.WriteLine("3. Update Record (Notes)");
                Console.WriteLine("4. Delete Record (Soft Delete)");
                Console.WriteLine("5. Hard Delete Record");
                Console.WriteLine("6. Generate Report");
                Console.WriteLine("7. Exit");
                Console.WriteLine("===============================================");
                Console.Write("Select Option: ");
                choice = Console.ReadLine();

                if (choice == "1")
                {
                    controller.AddRecord();
                }
                else if (choice == "2")
                {
                    controller.ViewRecords();
                }
                else if (choice == "3")
                {
                    controller.UpdateRecord();
                }
                else if (choice == "4")
                {
                    controller.DeleteRecord(false);
                }
                else if (choice == "5")
                {
                    controller.DeleteRecord(true);
                }
                else if (choice == "6")
                {
                    controller.GenerateReport();
                }
                else if (choice == "7")
                {
                    Console.WriteLine("Exiting... Goodbye!");
                    break;
                }
                else
                {
                    Console.WriteLine("Invalid option.");
                }
            }
        }
    }
}