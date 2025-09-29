using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureLoginPortal.Entity;
using SecureLoginPortal.Entity.Dto;
using SecureLoginPortal.Entity.Models;
using SecureLoginPortal.Services.Repository;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace SecureLoginPortal.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class JobController : ControllerBase
    {
        private readonly IJobRepository _repository;
        private readonly UserAccountContext _context;

        public JobController(IJobRepository repository, UserAccountContext context)
        {
            _repository = repository;
            _context = context;
        }
        [HttpGet("GetAllJobs")]
        public async Task<IActionResult> GetAllJobs()
        {
            var alljobs = await _repository.GetAllJobs();
            return Ok(alljobs);

        }
        [HttpGet("GetJobById")]
        public async Task<IActionResult> GetJobById(int id)
        {
            var jbiD =  await _repository.GetJobById(id);
            return Ok(jbiD);
        }
        [HttpPost("AddNewJobs")]
        public async Task<IActionResult> Addjobs([FromBody] Job jobs)
        {
            await _repository.AddJobs(jobs);
            return Ok(jobs);
        }
        [HttpPut("updateThejobs")]
        public async Task<IActionResult> UpdateJob([FromBody] Job job)
        {
            await _repository.UpdateJobs(job);
            return Ok();
        }
        [HttpDelete("Delete Jobs")]
        public async Task<IActionResult> DeleteJobs(int id)
        {
            await _repository.DeleteJobs(id);
            return Ok();
        }
        [HttpGet("GetAllJobSkills")]
        public async Task<IActionResult> GetAllJobSkills()
        {
            var AllJobSkills = await _repository.GetAllJobSkills();
            return Ok(AllJobSkills);

        }
        [HttpGet("GetJobSkillById")]
        public async Task<IActionResult> GetJobSkillById(int id)
        {
            var jbiD = await _repository.GetJobSkillById(id);
            return Ok(jbiD);
        }
        [HttpPost("AddJobSkills")]
        public async Task<IActionResult> AddJobSkills(int jobid,[FromBody] List<int> skillIds)
        {
            await _repository.AddJobSkills(jobid, skillIds);
            return Ok(new {message="Job Skills added Successfully"});
        }
        [HttpPut("updateThejobSkills")]
        public async Task<IActionResult> updateThejobSkills([FromBody] JobSkill jobskills)
        {
            await _repository.UpdateJobSkills(jobskills);
            return Ok();
        }
        [HttpDelete("Delete a Job Skill")]
        public async Task<IActionResult> DeleteJobSkill(int id)
        {
            await _repository.DeleteJobSkills(id);
            return Ok();
        }
        [HttpGet("MasterSkills")]
        public async Task<IActionResult> GetAllMasterSkills()
        {
            var skills = await _repository.GetAllMasterSkills();
            return Ok(skills);
        }
        [HttpPost("AdduserSkills")]
        public async Task<IActionResult> AddUserSkills(int userId, [FromBody] List<int> skillIds)
        {
            await _repository.AddUserSkills(userId, skillIds);
            return Ok(new { message = "Skills added successfully." });
        }
        [HttpPost("Apply")]
        public async Task<IActionResult> ApplyForJob(int userId, int jobId, [FromBody] List<int> skillIds)
        {
            var application = await _repository.ApplyJobs(userId, jobId, skillIds);
            return Ok(new
            {
                message = "Application submitted successfully.",
                application.ApplicationId,
                application.JobId,
                application.UserId,
                ATS_Score = application.ATScore,
                Status = application.Status.ToString()
            });
        }
        [HttpGet("GetAllApplications")]
        public async Task<IActionResult> GetAllApplications()
        {
            var applications = await _repository.GetAllJobApplications();
            return Ok(applications);
        }
        [HttpPost("AddCandidateProfile")]
        public async Task<IActionResult> AddCandidateProfile([FromBody] CandidateProfile candidateProfile)
        {
            await _repository.AddCandidateProfile(candidateProfile);
            return Ok(candidateProfile);
        }
        [HttpPut("UpdateCandidateProfile")]
        public async Task<IActionResult> UpdateCandidateProfile([FromBody] CandidateProfile candidateProfile)
        {
            await _repository.UpdateCandidateProfile(candidateProfile);
            return Ok();
        }
        [HttpGet("GetAllCandidateProfiles")]
        public async Task<IActionResult> GetAllCandidateProfiles()
        {
            var profiles = await _repository.GetAllCandidateProfiles();
            return Ok(profiles);
        }
        [HttpGet("GetJobApplicationById")]
        public async Task<IActionResult> GetJobApplicationById(int jobId)
        {
            var applications = await _repository.GetJobApplicationsByJobId(jobId);

            if (applications == null || applications.Count == 0)
                return NotFound(new { message = "No applications found for this job" });

            return Ok(applications);
        }
        [HttpGet("GetJobSkillsOnJobId")]
        public async Task<IActionResult> GetJobSkillsOnJobId(int jobId)
        {
            var skills = await _repository.GetJobskillsONJobID(jobId);
            if (skills == null || skills.Count == 0)
                return NotFound(new { message = "No skills found for this job" });
            return Ok(skills);
        }
       
        [HttpGet("GetSkillsForApplication")]
        public async Task<IActionResult> GetSkillsForApplication(int jobId, int userId)
        {
            var application = await _context.JobApplications
                .Include(a => a.Job)
                    .ThenInclude(j => j.JobSkills)
                        .ThenInclude(js => js.MasterSkill)
                .Include(a => a.UserAccount)
                    .ThenInclude(u => u.CandidateProfile)
                        .ThenInclude(cp => cp.UserSkills)
                            .ThenInclude(us => us.MasterSkill)
                .FirstOrDefaultAsync(a => a.JobId == jobId && a.UserId == userId);

            if (application == null)
                return NotFound("No application found for given jobId and userId");

            var jobSkills = application.Job?.JobSkills?
                .Select(js => js.MasterSkill!.SkillName)
                .Distinct()
                .ToList();

            var userSkills = application.UserAccount?.CandidateProfile?.UserSkills?
                .Select(us => us.MasterSkill!.SkillName)
                .Distinct()
                .ToList();

            return Ok(new
            {
                application.JobId,
                application.UserId,
                JobSkills = jobSkills,
                UserSkills = userSkills
            });
        }
        [HttpPost("upload-resume")]
        public async Task<IActionResult> UploadResume(int userId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded.");

            if (!file.FileName.EndsWith(".pdf"))
                return BadRequest("Only PDF files are allowed.");

            var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "Resumes");
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            var fileName = $"resume_{userId}_{DateTime.Now.Ticks}.pdf";
            var filePath = Path.Combine(folderPath, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            
            var candidate = await _context.candidateProfiles.FirstOrDefaultAsync(c => c.UserId == userId);
            if (candidate == null) return NotFound("Candidate not found.");

            candidate.ResumePath = $"Resumes/{fileName}";
            await _context.SaveChangesAsync();

            return Ok(new { message = "Resume uploaded successfully", path = candidate.ResumePath });
        }
        [HttpGet("View-resume")]
        public async Task<IActionResult> GetResume(int userId)
        {
            var candidate = await _context.candidateProfiles.FirstOrDefaultAsync(c => c.UserId == userId);
            if (candidate == null || string.IsNullOrEmpty(candidate.ResumePath))
                return NotFound("Resume not found.");

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), candidate.ResumePath);
            if (!System.IO.File.Exists(filePath))
                return NotFound("File not found on server.");

            var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            return File(fileStream, "application/pdf", Path.GetFileName(filePath));
        }
        [HttpPost("AddJobWithSkills")]
        public async Task<IActionResult> AddJobWithSkills([FromBody] CreatejobWithSkills dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.JobTitle) || dto.RequiredSkillIds.Count == 0)
                return BadRequest("Job details and at least one skill are required.");

            var job = new Job
            {
                JobTitle = dto.JobTitle,
                JobDescription = dto.JobDescription,
                MinRequiredExperience = dto.MinRequiredExperience,
                MaxRequiredExperience = dto.MaxRequiredExperience,
                Deadline = dto.Deadline,
                JobLocation = dto.JobLocation,
                Salary = dto.Salary,
                PostedDate = DateTime.UtcNow
            };

            await _repository.AddJobs(job); 
            await _repository.AddJobSkills(job.JobId, dto.RequiredSkillIds);

            return Ok(new
            {
                message = "Job and required skills added successfully.",
                JobId = job.JobId,
                job.JobTitle,
                job.JobLocation,
                RequiredSkills = dto.RequiredSkillIds
            });
        }
        [HttpPost("CreateProfileAndApply")]
       
        public async Task<IActionResult> CreateProfileAndApply([FromForm] CandidateProfileAndApplyDto form)
        {
            
            if (form.ResumeFile == null || form.ResumeFile.Length == 0)
                return BadRequest("Resume file is required.");
            if (!form.ResumeFile.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Only PDF resumes are allowed.");

            
            var userExists = await _context.UserAccounts.AnyAsync(u => u.UserId == form.UserId);
            if (!userExists)
                return NotFound($"User with ID {form.UserId} does not exist.");

            
            var job = await _context.Jobs
                .Include(j => j.JobSkills)
                .FirstOrDefaultAsync(j => j.JobId == form.JobId);
            if (job == null)
                return NotFound($"Job with ID {form.JobId} does not exist.");
            if (job.Deadline < DateTime.UtcNow)
                return BadRequest("Job application deadline has passed.");


            var alreadyApplied = await _context.JobApplications
                .AnyAsync(app => app.UserId == form.UserId && app.JobId == form.JobId);
            if (alreadyApplied)
                return BadRequest("User has already applied for this job.");

            
            var validSkillIds = await _context.MasterSkills
                .Where(ms => form.UserSkillIds.Contains(ms.MasterSkillId))
                .Select(ms => ms.MasterSkillId)
                .ToListAsync();

            if (validSkillIds.Count != form.UserSkillIds.Count)
                return BadRequest("One or more provided skills are invalid.");

            
            var candidateProfile = await _context.candidateProfiles
                .FirstOrDefaultAsync(cp => cp.UserId == form.UserId);

            if (candidateProfile == null)
            {
                candidateProfile = new CandidateProfile
                {
                    UserId = form.UserId,
                    FullName = form.FullName,
                    ContactNumber = form.ContactNumber,
                    Email = form.Email,
                    YearsOfExperience = form.YearsOfExperience
                };
                _context.candidateProfiles.Add(candidateProfile);
                await _context.SaveChangesAsync();
            }

            
            foreach (var skillId in validSkillIds)
            {
                var exists = await _context.userSkills
                    .AnyAsync(us => us.UserId == form.UserId && us.MasterSkillId == skillId);

                if (!exists)
                {
                    _context.userSkills.Add(new UserSkill
                    {
                        ProfileId = candidateProfile.ProfileId,
                        UserId = form.UserId,
                        MasterSkillId = skillId
                    });
                }
            }
            await _context.SaveChangesAsync();

            
            var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "Resumes");
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            var fileName = $"resume_{form.UserId}_{DateTime.Now.Ticks}.pdf";
            var filePath = Path.Combine(folderPath, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await form.ResumeFile.CopyToAsync(stream);
            }

            candidateProfile.ResumePath = $"Resumes/{fileName}";
            await _context.SaveChangesAsync();

            var application = await _repository.ApplyJobs(form.UserId, form.JobId, validSkillIds);

            return Ok(new
            {
                message = "Profile created, resume uploaded, and job applied successfully.",
                CandidateProfile = new
                {
                    candidateProfile.ProfileId,
                    candidateProfile.FullName,
                    candidateProfile.Email,
                    candidateProfile.YearsOfExperience,
                    candidateProfile.ResumePath
                },
                Application = new
                {
                    application.ApplicationId,
                    application.JobId,
                    application.UserId,
                    application.ATScore,
                    application.Status,
                    application.Recommended
                },
                validSkillIds
            });
        }
        [HttpGet("GetUserAppliedJobs")] 
        public async Task<IActionResult> GetUserAppliedJobs(int userId)
        {
            var applications = await _repository.GetUserAppliedJobs(userId);
            if(applications == null || applications.Count == 0)
                return NotFound(new { message = "No applications found for this user" });
            return Ok(applications);
        }
        [HttpGet("GetAllSubmissions")]
        public async Task<IActionResult> GetAllSubmissions([FromQuery] int? jobId = null,  [FromQuery] string? jobTitle=null)
        {
            var submissions = await _repository.GetJobApplicationsWithDetails(jobId, jobTitle);
            if (submissions == null || submissions.Count == 0)
                return NotFound(new { message = "No submissions found." });
            return Ok(submissions);
        }
        [HttpPut("Updatestatus")]
        public async Task<IActionResult> UpdateStatus(int applicationId, [FromBody] ApplicationStatus newStatus)
        {
            await _repository.UpdateApplicationStatus(applicationId, newStatus);
            return NoContent();
        }
        [HttpGet("jobDetailsForDashboard")]
        
        public async Task<IActionResult> GetJobDetails([FromQuery] int? jobId = null)
        {
            var jobs = await _repository.GetJobDetails(jobId);

            if (jobId.HasValue && !jobs.Any())
                return NotFound("Job not found");

            return Ok(jobs);
        }

    }
}
