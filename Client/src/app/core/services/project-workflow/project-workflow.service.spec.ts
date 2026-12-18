import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ProjectBoardDto, WorkItemTypeDto } from '../../models/board.models';
import { ProjectWorkflowService } from './project-workflow.service';

describe('ProjectWorkflowService', () => {
  let service: ProjectWorkflowService;
  let httpMock: HttpTestingController;

  const sampleType: WorkItemTypeDto = {
    id: 'wit-1',
    boardId: 'b-1',
    name: 'Incident',
    icon: 'warning',
    color: '#dc2626',
    description: null,
    hierarchyLevel: 0,
    isDefault: false,
    position: 'V',
    allowedStatusIds: ['col-1'],
  };

  const sampleSubBoard: ProjectBoardDto = {
    id: 'pb-1',
    boardId: 'b-1',
    name: 'Bug Triage',
    description: null,
    icon: 'bug_report',
    isDefault: false,
    position: 'W',
    filteredWorkItemTypeIds: ['wit-1'],
    columns: [
      {
        id: 'pbc-1',
        projectBoardId: 'pb-1',
        title: 'Triaging',
        position: 'V',
        wipLimit: null,
        enforceWipLimit: false,
        isCollapsed: false,
        mappedStatusIds: ['col-1'],
      },
    ],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), ProjectWorkflowService],
    });
    service = TestBed.inject(ProjectWorkflowService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('lists and creates work item types', async () => {
    const listPromise = firstValueFrom(service.listWorkItemTypes('b-1'));
    const listReq = httpMock.expectOne('/api/boards/b-1/work-types');
    expect(listReq.request.method).toBe('GET');
    listReq.flush([sampleType]);
    await expect(listPromise).resolves.toEqual([sampleType]);

    const createPromise = firstValueFrom(
      service.createWorkItemType('b-1', { name: 'Incident', allowedStatusIds: ['col-1'] }),
    );
    const createReq = httpMock.expectOne('/api/boards/b-1/work-types');
    expect(createReq.request.method).toBe('POST');
    createReq.flush(sampleType);
    await expect(createPromise).resolves.toEqual(sampleType);
  });

  it('manages project sub-boards and deletes work types with replacement query param', async () => {
    const boardPromise = firstValueFrom(
      service.createSubBoard('b-1', {
        name: 'Bug Triage',
        filteredWorkItemTypeIds: ['wit-1'],
        columns: [{ title: 'Triaging', mappedStatusIds: ['col-1'] }],
      }),
    );
    const boardReq = httpMock.expectOne('/api/boards/b-1/sub-boards');
    expect(boardReq.request.method).toBe('POST');
    boardReq.flush(sampleSubBoard);
    await expect(boardPromise).resolves.toEqual(sampleSubBoard);

    const delPromise = firstValueFrom(service.deleteWorkItemType('b-1', 'wit-1', 'wit-2'));
    const delReq = httpMock.expectOne('/api/boards/b-1/work-types/wit-1?replacementTypeId=wit-2');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);
    await expect(delPromise).resolves.toBeNull();
  });
});
