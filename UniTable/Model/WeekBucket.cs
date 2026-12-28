using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using UniTable.Model;
using UniTable.Properties;

namespace UniTable
{
	public partial class WeekBucket : ObservableObject
	{
		/// <summary>
		/// Gets or sets the list of all sessions for this week, in course order
		/// </summary>
		public List<Session> Sessions { get; set; } = [];

		private List<Session> _VisibleSessions = [];
		/// <summary>
		/// Gets the sessions of visible courses for this week, sorted by time,
		/// as updated using <see cref="UpdateVisibleSessions"/>
		/// </summary>
		public List<Session> VisibleSessions
		{
			get => _VisibleSessions;
			private set => SetProperty(ref _VisibleSessions, value);
		}

		/// <summary>
		/// Gets or sets the list of labels for each day of this week from Monday to Friday
		/// </summary>
		public List<string> Days { get; private set; } = [];

		/// <summary>
		/// Gets the date of the sunday this week starts from
		/// </summary>
		public DateTime StartOfWeek { get; private set; }

		private string _Statistics = "...";

		/// <summary>
		/// Gets the total duration of all selected classes
		/// for this week, as well as estimated time at uni,
		/// as calculated using <see cref="ComputeStatistics"/>
		/// </summary>
		public string Statistics
		{
			get => _Statistics;
			private set => SetProperty(ref _Statistics, value);
		}

		private readonly List<string> _Campuses;

		private List<CampusTime> _CampusTimes = [];
		/// <summary>
		/// Gets the times spent at each campus this week,
		/// as calculated using <see cref="ComputeStatistics"/>
		/// </summary>
		public List<CampusTime> CampusTimes
		{
			get => _CampusTimes;
			private set => SetProperty(ref _CampusTimes, value);
		}

		private double _MonthArmX = 0;
		/// <summary>
		/// Gets the number of pixels down the month arm must be
		/// </summary>
		public double MonthArmY => _MonthArmX * Session.PixelsPerHour;

		private double _MonthArmHeight = 0;
		/// <summary>
		/// Gets the number of pixels high the month arm should be
		/// </summary>
		public double MonthArmHeight => _MonthArmHeight * Session.PixelsPerHour;

		/// <summary>
		/// Creates a new WeekBucket with the specified start date, and initializes <see cref="Days"/>
		/// </summary>
		/// <param name="startOfWeek"></param>
		/// <param name="campuses">The name of each campus, by <see cref="Session.CampusIndex"/></param>
		public WeekBucket(DateTime startOfWeek, List<string> campuses)
		{
			StartOfWeek = startOfWeek;
			_Campuses = campuses;

			// For Monday to Saturday
			for (int i = 1; i < 7; i++)
			{
				DateTime day = startOfWeek.AddDays(i);
				string str = day.Day.ToString();
				if (day.Day == 1) str += " " + day.ToString("MMM");
				Days.Add(str);
			}

			int endOfWeek = startOfWeek.AddDays(6).Day;

			// Month arm
			if (endOfWeek <= 7)
			{
				_MonthArmHeight = int.Min(endOfWeek,6) * Session.HoursPerDay;
				_MonthArmX = int.Max(6 - endOfWeek, 0) * Session.HoursPerDay;
			}
			else if (startOfWeek.Day < 7)
			{
				_MonthArmHeight = (7 - startOfWeek.Day) * Session.HoursPerDay;
				_MonthArmX = 0;
			}
		}

		public override string ToString()
		{
			return $"{StartOfWeek:dd/MM}";
		}

		/// <summary>
		/// Calls property changed notifications on offset variables
		/// </summary>
		internal void InvalidateOffset()
		{
			OnPropertyChanged(nameof(MonthArmY));
			OnPropertyChanged(nameof(MonthArmHeight));
			foreach (Session session in Sessions) session.InvalidateOffset();
			foreach (CampusTime span in CampusTimes) span.InvalidateOffset();
		}

		/// <summary>
		/// Updates <see cref="VisibleSessions"/>, and lines up their markers without gaps for hidden courses
		/// </summary>
		internal void UpdateVisibleSessions()
		{
			List<Session> visibleSessions = Sessions.FindAll(s => s.CourseHeader.IsEnabled);

			// Number the markers in course order, before sorting by time
			for (int i = 0; i < visibleSessions.Count; i++) visibleSessions[i].InnerIndex = i;

			visibleSessions.Sort();
			VisibleSessions = visibleSessions;
		}

		/// <summary>
		/// Calculates <see cref="Statistics"/>,
		/// including total class time and total minimum time commuting and at uni,
		/// and updates <see cref="CampusTimes"/>
		/// </summary>
		/// <remarks>
		/// 'Spanner' Algorithm Copyright (c) CEC 2023.
		/// </remarks>
		internal (double, double) ComputeStatistics()
		{
			double totalClassHours = 0.0;
			double totalUniHours = 0.0;
			double totalFare = 0.0;

			List<Session> ValidSessions = VisibleSessions.FindAll(
				(session) => (session.UniClass.IsSelected && !session.IsOnline));

			List<CampusTime> campusTimes = [];

			if (ValidSessions.Count > 0)
			{
				Session? firstSessionOfDay = ValidSessions.First();
				for (int i = 0; i < ValidSessions.Count; i++)
				{
					Session session = ValidSessions[i];
					totalClassHours += session.Duration.TotalHours;

					// Start a new span if the day or campus is different to the last session, otherwise lengthen the current one
					if (i == 0
						|| session.StartTime.Date != ValidSessions[i - 1].StartTime.Date
						|| session.CampusIndex != ValidSessions[i - 1].CampusIndex)
					{
						campusTimes.Add(new(
							session,
							_Campuses[session.CampusIndex],
							Settings.Default.CommuteTime,
							campusTimes.LastOrDefault()));
					}
					else
					{
						campusTimes[^1].Extend(session);
					}

					if (i != 0 && session.StartTime.DayOfWeek != firstSessionOfDay.StartTime.DayOfWeek)
					{
						ComputeStatisticsForDay(firstSessionOfDay, ValidSessions[i - 1]);
						firstSessionOfDay = session;
					}
					if (i == ValidSessions.Count - 1)
					{
						ComputeStatisticsForDay(firstSessionOfDay, session);
					}
				}
			}

			CampusTimes = campusTimes;
			Statistics = $"{totalClassHours:#0.#}h, {totalUniHours:#0.#}h\n{totalFare:C}";

			return (totalClassHours, totalUniHours);

			void ComputeStatisticsForDay(Session firstSessionOfDay, Session lastSessionOfDay)
			{
				totalUniHours += (
					lastSessionOfDay.EndTime
					- firstSessionOfDay.StartTime
					+ Settings.Default.CommuteTime * 2).TotalHours;

				totalFare += GetFare(firstSessionOfDay.StartTime - Settings.Default.CommuteTime);
				totalFare += GetFare(lastSessionOfDay.EndTime + Settings.Default.CommuteUniToBusTime);
			}

			double GetFare(DateTime dateTime)
			{
				if (dateTime.TimeOfDay > new TimeSpan(9, 0, 0) && dateTime.TimeOfDay < new TimeSpan(15, 0, 0))
				{
					return Settings.Default.FareOffPeak;
				}
				else
				{
					return Settings.Default.FarePeak;
				}
			}
		}
	}
}
