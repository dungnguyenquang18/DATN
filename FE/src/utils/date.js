/**
 * Utility functions for date and time formatting (UTC <-> UTC+7 Vietnam Time)
 */

/**
 * Format a UTC date string or Date object to Vietnam local time (UTC+7)
 * @param {string|Date|null} utcDate - ISO UTC date string (e.g. "2026-11-19T03:30:00Z")
 * @param {string} mode - 'full' | 'time' | 'date' | 'compact'
 * @returns {string} Formatted string
 */
export function formatDateTimeVN(utcDate, mode = 'full') {
  if (!utcDate) return '-'
  try {
    const d = new Date(utcDate)
    if (isNaN(d.getTime())) return '-'

    // Options for Vietnam timezone (Asia/Ho_Chi_Minh)
    const timeZone = 'Asia/Ho_Chi_Minh'

    if (mode === 'time') {
      return d.toLocaleTimeString('vi-VN', {
        timeZone,
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
        hour12: false
      })
    }

    if (mode === 'time-hm') {
      return d.toLocaleTimeString('vi-VN', {
        timeZone,
        hour: '2-digit',
        minute: '2-digit',
        hour12: false
      })
    }

    if (mode === 'date') {
      return d.toLocaleDateString('vi-VN', {
        timeZone,
        day: '2-digit',
        month: '2-digit',
        year: 'numeric'
      })
    }

    if (mode === 'compact') {
      const time = d.toLocaleTimeString('vi-VN', {
        timeZone,
        hour: '2-digit',
        minute: '2-digit',
        hour12: false
      })
      const date = d.toLocaleDateString('vi-VN', {
        timeZone,
        day: '2-digit',
        month: '2-digit'
      })
      return `${time} ${date}`
    }

    // Default 'full'
    const time = d.toLocaleTimeString('vi-VN', {
      timeZone,
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
      hour12: false
    })
    const date = d.toLocaleDateString('vi-VN', {
      timeZone,
      day: '2-digit',
      month: '2-digit',
      year: 'numeric'
    })
    return `${time} ${date}`
  } catch (e) {
    return String(utcDate)
  }
}

/**
 * Format a window start and end to readable text (e.g. "03:15 - 03:30 19/11/2026")
 */
export function formatWindowRange(startUtc, endUtc) {
  if (!startUtc || !endUtc) return '-'
  const startTime = formatDateTimeVN(startUtc, 'time-hm')
  const endTime = formatDateTimeVN(endUtc, 'time-hm')
  const date = formatDateTimeVN(endUtc, 'date')
  return `${startTime} - ${endTime} (${date})`
}

/**
 * Convert local datetime string (e.g. from datetime-local input "2026-11-19T10:30") to UTC ISO string
 */
export function toUtcIsoString(localDateTimeStr) {
  if (!localDateTimeStr) return null
  const d = new Date(localDateTimeStr)
  if (isNaN(d.getTime())) return null
  return d.toISOString()
}
