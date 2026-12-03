// Put this file in: Data/SocietySeedData.cs
namespace Societix.Data;

internal sealed record SeedSociety(
    string Name, string Category, string Description, string Activities, string Domains,
    string Eligibility, string Recruitment, string EventTitle, string EventVenue);

internal static class SocietySeedData
{
    private static SeedSociety S(string name, string category, string description, string activities, string domains,
        string eligibility, string recruitment, string eventTitle, string eventVenue) =>
        new(name, category, description, activities, domains, eligibility, recruitment, eventTitle, eventVenue);

    private const string All = "UET students, all departments";

    public static readonly IReadOnlyList<SeedSociety> Societies = new[]
    {
        // --- Societies that already exist in your database (only category and domains are filled in, if missing) ---
        S("Music Society", "Arts & Culture", "Music, singing and musical events.", "Performances, music events",
          "Performance, Events, Media, Management, Audio Production", "UET students", "To be confirmed", "Open Mic Evening", "Student Centre"),
        S("Islamic Society", "Community", "Islamic learning and community activities.", "Learning sessions, events",
          "Management, Media, Events, Learning Sessions, Outreach", "UET students", "To be confirmed", "Seerah Study Circle", "Seminar Hall"),
        S("AKS Society", "Community", "Student collaboration and society activities.", "Events and student projects",
          "Events, Management, Media, Design, Outreach", "UET students", "To be confirmed", "Members Meet-up", "Student Centre"),
        S("BDS Society", "Community", "Student participation and collaborative activities.", "Events and teamwork",
          "Events, Logistics, Media, Design, Outreach", "UET students", "To be confirmed", "Team Building Day", "Main Lawn"),
        S("IDS Spectrum Society", "Data Science", "Data science, analytics and technical learning.", "Workshops, analytics projects",
          "Technical, Media, Management, Data Analysis, Workshops", "UET students", "To be confirmed", "Data Science Workshop", "Computer Lab 1"),

        // --- Technology ---
        S("Computing & Software Society", "Technology", "Peer-led programming workshops, coding contests and open-source sprints for students at every level.",
          "Weekly coding sessions, hackathons, code reviews", "Competitive Programming, Web Development, Open Source, Mobile Apps, Software Design, Events",
          All, "Open each semester", "Campus Code Sprint", "Computer Science Lab"),
        S("Cyber Security Society", "Technology", "Teaches ethical hacking and defensive security through capture-the-flag practice and hands-on labs.",
          "CTF practice, security talks, lab workshops", "Ethical Hacking, Network Security, Capture the Flag, Digital Forensics, Cryptography",
          "UET students; basic networking is helpful", "Skills check each semester", "Beginner CTF Night", "Networks Lab"),
        S("Cloud & DevOps Society", "Technology", "Helps students deploy real projects using cloud platforms, containers and automated pipelines.",
          "Deployment workshops, project clinics", "Cloud Computing, Docker, CI/CD, Linux, Version Control",
          "UET students; programming basics are helpful", "Open all year", "Ship It: Deploy Your First App", "IT Seminar Room"),

        // --- Artificial Intelligence ---
        S("Artificial Intelligence Society", "Artificial Intelligence", "Explores modern AI through reading groups, student projects and talks from practitioners.",
          "Paper reading groups, AI project showcases", "Machine Learning, Computer Vision, Natural Language Processing, AI Ethics, Research",
          "UET students; Python basics are helpful", "Open each semester", "AI Paper Club Kickoff", "Seminar Hall"),
        S("Applied Machine Learning Society", "Artificial Intelligence", "Builds and evaluates machine learning models on real datasets through team projects.",
          "Model-building sprints, prediction contests", "Model Training, Feature Engineering, Deep Learning, MLOps, Data Preparation",
          "UET students; Python and statistics basics", "Application with a short project review", "Prediction Contest Day", "Computer Lab 2"),

        // --- Data Science ---
        S("Data Analytics Society", "Data Science", "Teaches students to turn raw data into dashboards, reports and decisions.",
          "Dashboard workshops, data challenges", "Data Visualization, SQL, Dashboards, Excel Analytics, Data Storytelling",
          All, "Open each semester", "Dashboard in a Day", "Computer Lab 1"),
        S("Statistics & Probability Society", "Data Science", "Builds statistical intuition with problem-solving sessions, simulations and applied case studies.",
          "Problem clubs, simulation workshops", "Probability, Statistical Inference, Experiment Design, R Programming, Data Modelling",
          "UET students; calculus is helpful", "Open each semester", "Probability Puzzle Night", "Mathematics Seminar Room"),

        // --- Robotics ---
        S("Robotics Society", "Robotics", "Designs, builds and competes with student robots, from line followers to autonomous platforms.",
          "Build nights, robotics competitions", "Mechanical Design, Control Systems, Sensors, Arduino, Competitions, 3D Printing",
          All, "Trials each semester", "Line Follower Challenge", "Mechatronics Workshop"),
        S("Drone & UAV Society", "Robotics", "Studies flight dynamics and builds small drones for mapping and inspection projects.",
          "Flight tests, drone-building workshops", "Flight Control, Aerodynamics, Drone Building, Aerial Mapping, Safety Planning",
          "UET students, engineering preferred", "Interview-based, once a semester", "First Flight Day", "Sports Ground"),
        S("Embedded Systems & IoT Society", "Robotics", "Teaches microcontroller programming and connected-device projects for homes, labs and campus.",
          "Hardware labs, IoT prototype showcases", "Microcontrollers, IoT, Sensors, PCB Design, Firmware",
          "UET students; electronics basics are helpful", "Open each semester", "IoT Prototype Showcase", "Electronics Lab"),

        // --- Engineering ---
        S("Electrical & Electronics Society", "Engineering", "Supports electrical students with circuit workshops, industry visits and project exhibitions.",
          "Circuit workshops, industry visits, exhibitions", "Circuit Design, Power Systems, Electronics, Industry Visits, Project Exhibitions",
          "UET students, electrical and electronics departments", "Open all year", "Circuit Design Workshop", "Electrical Engineering Lab"),
        S("Mechanical Engineering Society", "Engineering", "Brings mechanical students together for design challenges, workshop skills and plant visits.",
          "CAD workshops, design challenges, plant visits", "CAD Design, Manufacturing, Thermodynamics, Prototyping, Industry Visits",
          "UET students, mechanical departments", "Open all year", "CAD Design Challenge", "Mechanical Workshop"),

        // --- Business ---
        S("Entrepreneurship Society", "Business", "Helps students test business ideas through pitch practice, mentor sessions and startup competitions.",
          "Pitch nights, startup bootcamps, mentor talks", "Startup Planning, Pitching, Business Models, Mentorship, Networking",
          All, "Open each semester", "Startup Pitch Night", "Main Auditorium"),
        S("Finance & Investment Society", "Business", "Introduces personal finance, markets and investing through case studies and simulated trading.",
          "Market simulations, finance talks", "Personal Finance, Stock Markets, Financial Analysis, Economics, Case Competitions",
          All, "Open each semester", "Market Simulation Challenge", "Seminar Hall"),
        S("Marketing & Brand Society", "Business", "Runs campaign challenges and workshops on branding, content and consumer research.",
          "Campaign challenges, brand workshops", "Digital Marketing, Branding, Content Strategy, Consumer Research, Social Media",
          All, "Open each semester", "Brand in 48 Hours", "Student Centre"),

        // --- Debating and speaking ---
        S("Debating Society", "Debating", "Trains students in parliamentary-style debate and represents the university at inter-varsity tournaments.",
          "Weekly practice debates, inter-varsity tournaments", "Parliamentary Debate, Argumentation, Research, Adjudication, Public Speaking",
          All, "Trial debate each semester", "Inter-Department Debate Round", "Seminar Hall"),
        S("Model United Nations Society", "Debating", "Simulates UN committees so students practise diplomacy, negotiation and policy writing.",
          "Mock committees, conference delegations", "Diplomacy, Negotiation, Policy Writing, International Relations, Research",
          All, "Open each semester", "Mock Security Council Session", "Conference Room"),
        S("Public Speaking Society", "Debating", "Builds confidence through prepared talks, impromptu rounds and constructive feedback.",
          "Speech practice, impromptu rounds, feedback circles", "Public Speaking, Storytelling, Impromptu Speaking, Presentation Skills, Leadership",
          All, "Open all year", "Impromptu Speaking Night", "Student Centre"),

        // --- Media, film and photography ---
        S("Media & Broadcasting Society", "Media", "Produces campus news, podcasts and live coverage of university events.",
          "Campus podcast, event coverage, news bulletins", "Journalism, Podcasting, Video Editing, Social Media, Anchoring",
          All, "Interview-based, once a semester", "Campus Podcast Recording", "Media Studio"),
        S("Film Society", "Media", "Screens and discusses films, and produces short films written and shot by students.",
          "Screenings, short-film production, critique nights", "Screenwriting, Directing, Cinematography, Editing, Film Criticism",
          All, "Open each semester", "Short Film Screening Night", "Auditorium"),
        S("Photography Society", "Photography", "Runs photo walks, editing workshops and exhibitions of student work.",
          "Photo walks, editing workshops, exhibitions", "Portrait Photography, Landscape, Photo Editing, Event Coverage, Exhibitions",
          All, "Portfolio review each semester", "Campus Photo Walk", "Main Gate"),

        // --- Arts and literature ---
        S("Fine Arts Society", "Arts & Culture", "Creates space for painting, sketching and mixed-media work, with exhibitions on campus.",
          "Studio sessions, exhibitions, mural projects", "Painting, Sketching, Mural Art, Mixed Media, Exhibitions",
          All, "Open all year", "Open Studio Day", "Art Room"),
        S("Drama & Theatre Society", "Arts & Culture", "Writes, rehearses and stages plays and street theatre for campus audiences.",
          "Play productions, street theatre, acting workshops", "Acting, Script Writing, Stage Design, Direction, Street Theatre",
          All, "Audition required", "Street Theatre Performance", "Main Lawn"),
        S("Literary Society", "Literature", "Gathers readers and writers for book discussions, open mics and writing contests.",
          "Book discussions, writing contests, open mics", "Fiction, Poetry, Book Reviews, Essay Writing, Editing",
          All, "Open all year", "Open Mic and Book Swap", "Library Lawn"),
        S("Urdu Adab Society", "Literature", "Celebrates Urdu poetry and prose with mushairas, recitation contests and literary evenings.",
          "Mushairas, recitation contests, literary evenings", "Urdu Poetry, Recitation, Prose Writing, Mushaira, Translation",
          All, "Open all year", "Mushaira Evening", "Auditorium"),

        // --- Sports ---
        S("Cricket Society", "Sports", "Organises intra-department matches, practice sessions and trials for university teams.",
          "Practice sessions, tournaments, team trials", "Batting and Bowling, Team Selection, Tournaments, Coaching, Fitness",
          All, "Trials each semester", "Inter-Department Cricket Trials", "Cricket Ground"),
        S("Football Society", "Sports", "Runs weekly training and inter-department leagues for players of every level.",
          "Weekly training, league fixtures", "Training, League Management, Refereeing, Coaching, Team Tactics",
          All, "Trials each semester", "League Opening Fixture", "Football Ground"),
        S("Fitness & Wellness Society", "Sports", "Promotes regular exercise and healthy habits through group workouts and wellness talks.",
          "Group workouts, wellness talks, fitness challenges", "Strength Training, Cardio, Nutrition Awareness, Mental Wellbeing, Yoga",
          All, "Open all year", "Sunrise Group Workout", "Sports Ground"),

        // --- Social work ---
        S("Social Welfare Society", "Social Work", "Organises donation drives and community service projects in and around Lahore.",
          "Donation drives, community service days", "Fundraising, Volunteering, Community Outreach, Project Management, Awareness Campaigns",
          All, "Open all year", "Winter Clothes Drive", "Student Centre"),
        S("Blood Donors Society", "Social Work", "Connects student donors with patients and runs regular campus blood donation camps.",
          "Donation camps, donor registry, awareness sessions", "Blood Donation, Volunteer Coordination, Health Awareness, Partnerships, Outreach",
          All, "Open all year", "Campus Blood Donation Camp", "Medical Centre"),
        S("Community Teaching Society", "Social Work", "Sends student volunteers to teach and mentor children and adult learners.",
          "Weekend classes, tutoring, curriculum design", "Teaching, Mentoring, Curriculum Design, Literacy, Volunteering",
          All, "Interview-based, once a semester", "Volunteer Teacher Orientation", "Seminar Room"),

        // --- Environment ---
        S("Environmental Society", "Environment", "Leads tree plantations, clean-up drives and campaigns for a greener campus.",
          "Plantation drives, clean-ups, awareness campaigns", "Tree Plantation, Waste Management, Sustainability, Awareness Campaigns, Recycling",
          All, "Open all year", "Campus Plantation Drive", "Main Lawn"),
        S("Renewable Energy Society", "Environment", "Explores solar and other clean-energy technologies through projects and campus energy audits.",
          "Solar workshops, energy audits, projects", "Solar Energy, Energy Efficiency, Sustainability, Research, Prototyping",
          "UET students, engineering preferred", "Open each semester", "Solar Panel Workshop", "Energy Lab"),

        // --- Science ---
        S("Physics & Astronomy Society", "Science", "Hosts stargazing nights, physics demonstrations and discussion circles.",
          "Stargazing, demonstrations, discussion circles", "Astronomy, Astrophysics, Physics Demonstrations, Observation, Science Communication",
          All, "Open all year", "Stargazing Night", "Sports Ground"),
        S("Mathematics Society", "Science", "Runs problem-solving circles, quiz contests and talks that make mathematics approachable.",
          "Problem circles, quizzes, guest talks", "Problem Solving, Mathematical Modelling, Quizzes, Number Theory, Competitions",
          All, "Open all year", "Math Quiz Contest", "Mathematics Seminar Room"),

        // --- Gaming ---
        S("Game Development Society", "Gaming", "Teaches students to design and build games, from first prototypes to game jam entries.",
          "Game jams, engine workshops, playtesting sessions", "Game Design, Unity, 3D Art, Game Audio, Playtesting",
          All, "Portfolio or project review", "48-Hour Game Jam", "Computer Lab 2"),
        S("Esports Society", "Gaming", "Runs campus tournaments and trains teams for inter-university esports competitions.",
          "Tournaments, team practice, live streams", "Tournament Organising, Team Management, Streaming, Event Production, Coaching",
          All, "Trials each semester", "Campus Esports Cup", "Student Centre"),
    };
}