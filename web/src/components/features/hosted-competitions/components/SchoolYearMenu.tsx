'use client'

import { ChevronDown } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { Button } from '@/components/shared/components/Button'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuTrigger,
} from '@/components/shared/components/DropdownMenu'

import type { SchoolYearRun } from '../model/hosted-competition-state'
import { schoolYearName } from '../model/hosted-competition-state'

/**
 * Props for the {@link SchoolYearMenu} component.
 */
type SchoolYearMenuProps = {
  /** Every school year on the board, the newest first. */
  years: SchoolYearRun[]
  /** The school year the list shows. */
  shownYear: SchoolYearRun
  /** Moves the list to another school year. */
  onPick: (year: SchoolYearRun) => void
}

/**
 * A menu of the school years the board holds, its button naming the one the list shows. It draws nothing until
 * there is more than one year to pick from.
 */
export function SchoolYearMenu({ years, shownYear, onPick }: SchoolYearMenuProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // A single year has nothing to pick
  if (years.length < 2) {
    return null
  }

  // The shown year's name
  const shownYearName = schoolYearName(shownYear.startYear)

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          variant="ghost"
          size="sm"
          className="gap-1 px-2 tabular-nums"
          aria-label={`${t('schoolYear')} ${shownYearName}`}
        >
          {shownYearName}
          <ChevronDown size={14} aria-hidden />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {years.map((year) => (
          <DropdownMenuCheckboxItem
            key={year.startYear}
            checked={year === shownYear}
            onCheckedChange={() => onPick(year)}
            className="tabular-nums"
          >
            {schoolYearName(year.startYear)}
          </DropdownMenuCheckboxItem>
        ))}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
